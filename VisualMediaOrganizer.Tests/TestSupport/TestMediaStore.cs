using System.Globalization;
using Apollo.Core.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Startup;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>
/// A media store in an in-memory file system with a patched in-memory DB and the app's services, wired with a fixed
/// clock (UTC local time) and file retries without pauses. A separate source folder lies outside
/// the store. Nothing touches the disk.
/// </summary>
public sealed class TestMediaStore : IDisposable
{
    private const string VirtualBaseDirectory = @"C:\vmo-tests";

    public TestMediaStore()
    {
        FileSystem = new InMemoryFileSystem(Time);
        Database = new InMemoryMediaStoreDatabase(FileSystem);
        Files = new TestFiles(FileSystem);
        FileSystem.CreateDirectory(Root);
        FileSystem.CreateDirectory(SourceRoot);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddVisualMediaOrganizer(Root);
        services.AddSingleton<IFileSystem>(FileSystem);
        services.AddSingleton<IMediaStoreDatabase>(Database);
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton(new StoreRetryPolicy(3, [TimeSpan.Zero]));
        services.AddSingleton(new ScanOptions(2));
        Services = services.BuildServiceProvider();

        Get<MediaStoreLayout>().Ensure();
        Get<DatabaseSetup>().Run();
    }

    /// <summary>The (virtual) folder that contains the store and the source folder.</summary>
    public string BaseDirectory => VirtualBaseDirectory;
    public string Root { get; } = Path.Combine(VirtualBaseDirectory, "store");
    public string SourceRoot { get; } = Path.Combine(VirtualBaseDirectory, "source");
    public ServiceProvider Services { get; }
    public TestTimeProvider Time { get; } = new();
    public InMemoryFileSystem FileSystem { get; }
    public InMemoryMediaStoreDatabase Database { get; }
    public TestFiles Files { get; }
    public MediaStorePaths Paths => Get<MediaStorePaths>();

    public T Get<T>()
        where T : notnull
    {
        return Services.GetRequiredService<T>();
    }

    public string Absolute(string relativePath)
    {
        return Paths.ToAbsolute(relativePath);
    }

    public T Read<T>(Func<IWithinTransactionExecutor, T> query)
    {
        using var accessor = Get<IDatabaseAccessorFactory>().Create();
        return accessor.ExecuteInReadTransaction(query);
    }

    public void Write(Action<IWithinTransactionExecutor> action)
    {
        using var accessor = Get<IDatabaseAccessorFactory>().Create();
        accessor.ExecuteInTransaction(action);
    }

    /// <summary>Runs a scalar query; the value column must be named V.</summary>
    public long Scalar(string sql)
    {
        return Read(tx => tx.ExecuteQuery(sql, r => r.GetLong("V"))[0]);
    }

    public int Count(string table, string? where = null)
    {
        var sql = string.Create(CultureInfo.InvariantCulture, $"SELECT COUNT(*) AS V FROM {table}") + (where == null ? string.Empty : $" WHERE {where}");
        return (int)Scalar(sql);
    }

    public void Dispose()
    {
        Services.Dispose();
        Database.Dispose();
        SqliteConnection.ClearAllPools();
    }
}
