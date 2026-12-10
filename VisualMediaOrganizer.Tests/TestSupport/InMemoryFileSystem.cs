using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>
/// A thread-safe file system in memory that behaves like NTFS where the app relies on it: drive-letter paths,
/// case-insensitive but case-preserving names, timestamps from the given clock and the usual .NET exceptions.
/// Never touches the disk. Junctions and inaccessible folders do not exist here.
/// </summary>
public sealed class InMemoryFileSystem : IFileSystem
{
    private const char Separator = '\\';

    private readonly object _lock = new();
    private readonly Dictionary<string, DirectoryNode> _drives = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _lockedFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _timeProvider;

    public InMemoryFileSystem(TimeProvider timeProvider, string currentDirectory = @"C:\")
    {
        _timeProvider = timeProvider;
        if (!IsDrivePath(currentDirectory))
        {
            throw new ArgumentException("The current directory must be a fully qualified drive path.", nameof(currentDirectory));
        }

        CurrentDirectory = Normalize(currentDirectory);
    }

    /// <summary>The folder relative paths are resolved against.</summary>
    public string CurrentDirectory { get; }

    private DateTime Now => _timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>Simulates a file opened exclusively by another process: moving or deleting it throws an IOException.</summary>
    public void Lock(string path)
    {
        lock (_lock)
        {
            _lockedFiles.Add(Resolve(path).FullPath);
        }
    }

    public void Unlock(string path)
    {
        lock (_lock)
        {
            _lockedFiles.Remove(Resolve(path).FullPath);
        }
    }

    public string GetFullPath(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var unified = path.Replace('/', Separator);
        if (unified.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new ArgumentException($"UNC paths are not supported: '{path}'.", nameof(path));
        }

        if (!IsDrivePath(unified))
        {
            unified = unified.StartsWith(Separator)
                ? CurrentDirectory[..2] + unified
                : CurrentDirectory + Separator + (HasDrive(unified) ? unified[2..] : unified);
        }

        return Normalize(unified);
    }

    public bool FileExists(string path)
    {
        lock (_lock)
        {
            return TryResolve(path, out var location) && Find(location) is FileNode;
        }
    }

    public long GetFileSize(string path)
    {
        lock (_lock)
        {
            return RequireFile(path).Content.Length;
        }
    }

    public DateTime GetCreationTimeUtc(string path)
    {
        lock (_lock)
        {
            return RequireFile(path).CreationUtc;
        }
    }

    public DateTime GetLastWriteTimeUtc(string path)
    {
        lock (_lock)
        {
            return RequireFile(path).LastWriteUtc;
        }
    }

    public void SetCreationTimeUtc(string path, DateTime utc)
    {
        lock (_lock)
        {
            RequireFile(path).CreationUtc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        }
    }

    public void SetLastWriteTimeUtc(string path, DateTime utc)
    {
        lock (_lock)
        {
            RequireFile(path).LastWriteUtc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        }
    }

    public Stream OpenRead(string path)
    {
        lock (_lock)
        {
            // Contents are replaced on write, never changed in place, so the stream sees a stable snapshot.
            return new MemoryStream(RequireFile(path).Content, writable: false);
        }
    }

    public Stream CreateNew(string path)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            var parent = RequireParent(location);
            if (parent.Children.ContainsKey(location.Name))
            {
                throw new IOException($"The file '{location.FullPath}' already exists.");
            }

            var now = Now;
            var file = new FileNode(location.Name) { CreationUtc = now, LastWriteUtc = now };
            parent.Children.Add(file.Name, file);
            return new CommittingStream(this, file);
        }
    }

    public void CopyFile(string from, string to, bool overwrite)
    {
        lock (_lock)
        {
            var source = RequireFile(from);
            var target = Resolve(to);
            var parent = RequireParent(target);
            var name = target.Name;
            if (parent.Children.TryGetValue(target.Name, out var existing))
            {
                if (ReferenceEquals(existing, source))
                {
                    throw new IOException($"The file '{target.FullPath}' cannot be copied onto itself.");
                }

                if (existing is DirectoryNode || !overwrite)
                {
                    throw new IOException($"The file '{target.FullPath}' already exists.");
                }

                name = existing.Name;
                parent.Children.Remove(existing.Name);
            }

            var copy = new FileNode(name) { Content = source.Content, CreationUtc = Now, LastWriteUtc = source.LastWriteUtc };
            parent.Children.Add(copy.Name, copy);
        }
    }

    public void MoveFile(string from, string to, bool overwrite = false)
    {
        lock (_lock)
        {
            var sourceLocation = Resolve(from);
            var source = Find(sourceLocation) as FileNode
                ?? throw new FileNotFoundException($"Could not find file '{sourceLocation.FullPath}'.", sourceLocation.FullPath);
            ThrowIfLocked(sourceLocation.FullPath);
            var target = Resolve(to);
            var targetParent = RequireParent(target);
            if (targetParent.Children.TryGetValue(target.Name, out var existing) && !ReferenceEquals(existing, source))
            {
                if (existing is DirectoryNode || !overwrite)
                {
                    throw new IOException($"Cannot create '{target.FullPath}' because a file or directory with the same name already exists.");
                }

                targetParent.Children.Remove(existing.Name);
            }

            Detach(sourceLocation, source);
            source.Name = target.Name;
            targetParent.Children.Add(source.Name, source);
        }
    }

    public void DeleteFile(string path)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            if (location.Segments.Count == 0)
            {
                throw new IOException($"'{location.FullPath}' is a drive root.");
            }

            // Like File.Delete: a missing file is ignored, also when its folder is missing.
            var parent = FindDirectory(location.ParentSegments, location.Drive);
            if (parent == null || !parent.Children.TryGetValue(location.Name, out var node))
            {
                return;
            }

            if (node is DirectoryNode)
            {
                throw new UnauthorizedAccessException($"Access to the path '{location.FullPath}' is denied.");
            }

            ThrowIfLocked(location.FullPath);

            parent.Children.Remove(node.Name);
        }
    }

    private void ThrowIfLocked(string fullPath)
    {
        if (_lockedFiles.Contains(fullPath))
        {
            throw new IOException($"The process cannot access the file '{fullPath}' because it is being used by another process.");
        }
    }

    public bool DirectoryExists(string path)
    {
        lock (_lock)
        {
            return TryResolve(path, out var location) && Find(location) is DirectoryNode;
        }
    }

    public void CreateDirectory(string path)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            var current = Drive(location.Drive);
            foreach (var segment in location.Segments)
            {
                if (!current.Children.TryGetValue(segment, out var child))
                {
                    child = new DirectoryNode(segment);
                    current.Children.Add(segment, child);
                }

                current = child as DirectoryNode
                    ?? throw new IOException($"Cannot create '{location.FullPath}' because a file with the same name already exists.");
            }
        }
    }

    public void DeleteDirectory(string path, bool recursive = false)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            if (location.Segments.Count == 0)
            {
                throw new IOException($"The drive root '{location.FullPath}' cannot be deleted.");
            }

            var directory = RequireDirectory(location);
            if (directory.Children.Count > 0 && !recursive)
            {
                throw new IOException($"The directory '{location.FullPath}' is not empty.");
            }

            Detach(location, directory);
        }
    }

    public void MoveDirectory(string from, string to)
    {
        lock (_lock)
        {
            var sourceLocation = Resolve(from);
            if (sourceLocation.Segments.Count == 0)
            {
                throw new IOException($"The drive root '{sourceLocation.FullPath}' cannot be moved.");
            }

            var source = RequireDirectory(sourceLocation);
            var target = Resolve(to);
            var isCaseOnlyRename = string.Equals(sourceLocation.FullPath, target.FullPath, StringComparison.OrdinalIgnoreCase);
            if (!isCaseOnlyRename && MediaStorePaths.IsInsideOrEqual(target.FullPath, sourceLocation.FullPath))
            {
                throw new IOException($"The directory '{sourceLocation.FullPath}' cannot be moved into itself.");
            }

            var targetParent = RequireParent(target);
            if (!isCaseOnlyRename && targetParent.Children.ContainsKey(target.Name))
            {
                throw new IOException($"Cannot create '{target.FullPath}' because a file or directory with the same name already exists.");
            }

            Detach(sourceLocation, source);
            source.Name = target.Name;
            targetParent.Children.Add(source.Name, source);
        }
    }

    public IEnumerable<string> EnumerateFiles(string path, bool recursive)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            var files = new List<string>();
            CollectFiles(RequireDirectory(location), location.FullPath, recursive, files);
            return files;
        }
    }

    public IEnumerable<string> EnumerateDirectories(string path)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            return SortedChildren(RequireDirectory(location))
                .OfType<DirectoryNode>()
                .Select(directory => Combine(location.FullPath, directory.Name))
                .ToList();
        }
    }

    public IEnumerable<FileSystemEntry> EnumerateEntries(string path)
    {
        lock (_lock)
        {
            var location = Resolve(path);
            return SortedChildren(RequireDirectory(location))
                .Select(node => new FileSystemEntry(Combine(location.FullPath, node.Name), node.Name, node is DirectoryNode, IsLink: false))
                .ToList();
        }
    }

    private void Commit(FileNode file, byte[] content)
    {
        lock (_lock)
        {
            file.Content = content;
            file.LastWriteUtc = Now;
        }
    }

    private static void CollectFiles(DirectoryNode directory, string fullPath, bool recursive, List<string> files)
    {
        foreach (var child in SortedChildren(directory))
        {
            var childPath = Combine(fullPath, child.Name);
            if (child is FileNode)
            {
                files.Add(childPath);
            }
            else if (recursive)
            {
                CollectFiles((DirectoryNode)child, childPath, recursive, files);
            }
        }
    }

    private static IEnumerable<Node> SortedChildren(DirectoryNode directory)
    {
        return directory.Children.Values.OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase);
    }

    private static string Combine(string folder, string name)
    {
        return folder.EndsWith(Separator) ? folder + name : folder + Separator + name;
    }

    private static bool HasDrive(string path) => path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':';

    private static bool IsDrivePath(string path) => HasDrive(path) && path.Length >= 3 && (path[2] == Separator || path[2] == '/');

    /// <summary>Collapses "." and ".." of a fully qualified drive path and drops empty segments and the trailing separator.</summary>
    private static string Normalize(string drivePath)
    {
        var segments = new List<string>();
        foreach (var segment in drivePath[3..].Split([Separator, '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }

                continue;
            }

            segments.Add(segment);
        }

        return char.ToUpperInvariant(drivePath[0]) + @":\" + string.Join(Separator, segments);
    }

    private Location Resolve(string path)
    {
        var fullPath = GetFullPath(path);
        var segments = fullPath[3..].Split(Separator, StringSplitOptions.RemoveEmptyEntries);
        return new Location(fullPath, fullPath[..2], segments);
    }

    private bool TryResolve(string path, out Location location)
    {
        try
        {
            location = Resolve(path);
            return true;
        }
        catch (ArgumentException)
        {
            location = null!;
            return false;
        }
    }

    private DirectoryNode Drive(string drive)
    {
        if (!_drives.TryGetValue(drive, out var root))
        {
            root = new DirectoryNode(drive + Separator);
            _drives.Add(drive, root);
        }

        return root;
    }

    private DirectoryNode? FindDirectory(IReadOnlyList<string> segments, string drive)
    {
        var current = Drive(drive);
        foreach (var segment in segments)
        {
            if (!current.Children.TryGetValue(segment, out var child) || child is not DirectoryNode directory)
            {
                return null;
            }

            current = directory;
        }

        return current;
    }

    private Node? Find(Location location)
    {
        if (location.Segments.Count == 0)
        {
            return Drive(location.Drive);
        }

        var parent = FindDirectory(location.ParentSegments, location.Drive);
        return parent != null && parent.Children.TryGetValue(location.Name, out var node) ? node : null;
    }

    private FileNode RequireFile(string path)
    {
        var location = Resolve(path);
        return Find(location) as FileNode
            ?? throw new FileNotFoundException($"Could not find file '{location.FullPath}'.", location.FullPath);
    }

    private DirectoryNode RequireDirectory(Location location)
    {
        return Find(location) as DirectoryNode
            ?? throw new DirectoryNotFoundException($"Could not find a part of the path '{location.FullPath}'.");
    }

    private DirectoryNode RequireParent(Location location)
    {
        if (location.Segments.Count == 0)
        {
            throw new IOException($"'{location.FullPath}' is a drive root.");
        }

        return FindDirectory(location.ParentSegments, location.Drive)
            ?? throw new DirectoryNotFoundException($"Could not find a part of the path '{location.FullPath}'.");
    }

    private void Detach(Location location, Node node)
    {
        FindDirectory(location.ParentSegments, location.Drive)!.Children.Remove(node.Name);
    }

    /// <summary>A normalized path split into drive and segments.</summary>
    private sealed record Location(string FullPath, string Drive, IReadOnlyList<string> Segments)
    {
        public string Name => Segments[^1];

        public IReadOnlyList<string> ParentSegments => Segments.Take(Segments.Count - 1).ToList();
    }

    private abstract class Node(string name)
    {
        public string Name { get; set; } = name;
    }

    private sealed class DirectoryNode(string name) : Node(name)
    {
        public Dictionary<string, Node> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class FileNode(string name) : Node(name)
    {
        public byte[] Content { get; set; } = [];

        public DateTime CreationUtc { get; set; }

        public DateTime LastWriteUtc { get; set; }
    }

    /// <summary>Collects written bytes and stores them in the file when disposed.</summary>
    private sealed class CommittingStream(InMemoryFileSystem owner, FileNode file) : MemoryStream
    {
        private bool _committed;

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_committed)
            {
                _committed = true;
                owner.Commit(file, ToArray());
            }

            base.Dispose(disposing);
        }
    }
}
