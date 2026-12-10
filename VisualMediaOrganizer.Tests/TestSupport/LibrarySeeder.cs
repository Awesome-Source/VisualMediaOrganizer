using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>Puts collections and library items (with real files in library/) directly into a test store.</summary>
public sealed class LibrarySeeder
{
    private readonly TestMediaStore _store;

    public LibrarySeeder(TestMediaStore store)
    {
        _store = store;
    }

    public Collection Collection(int year, string name)
    {
        return _store.Get<CollectionService>().Create(year, name);
    }

    public int AddItem(Collection collection, string fileName, DateTime? timestampUtc = null, string? content = null)
    {
        var timestamp = timestampUtc ?? TestFiles.Utc(collection.Year);
        var storedPath = StoredPaths.LibraryFile(collection.Year, collection.Name, fileName);
        var absolutePath = _store.Absolute(storedPath);
        _store.Files.Create(Path.GetDirectoryName(absolutePath)!, fileName, timestamp, content);

        var fileType = FileTypeRegistry.GetByExtension(Path.GetExtension(fileName));
        var file = new MediaFileData(
            _store.Files.Sha256(absolutePath),
            _store.FileSystem.GetFileSize(absolutePath),
            timestamp,
            timestamp,
            timestamp,
            collection.Year,
            fileType.MediaType,
            fileName,
            fileType.Extension,
            fileType.MimeType,
            null);

        var id = 0;
        _store.Write(tx => id = _store.Get<MediaItemRepository>().Insert(tx, file, collection.Id, storedPath, null, timestamp));
        return id;
    }

    public MediaItem Item(int id)
    {
        return _store.Read(tx => _store.Get<MediaItemRepository>().GetById(tx, id))!;
    }

    public MediaItem? FindItem(int id)
    {
        return _store.Read(tx => _store.Get<MediaItemRepository>().GetById(tx, id));
    }
}
