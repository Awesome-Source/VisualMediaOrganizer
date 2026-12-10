using Apollo.Sqlite;
using Microsoft.Extensions.Logging;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Creates one accessor (one connection) per request or background operation. Accessors are never shared across threads.</summary>
public interface IDatabaseAccessorFactory
{
    SqliteDataBaseAccessor Create();
}

public sealed class DatabaseAccessorFactory : IDatabaseAccessorFactory
{
    private readonly IMediaStoreDatabase _database;
    private readonly ILogger _logger;

    public DatabaseAccessorFactory(IMediaStoreDatabase database, ILoggerFactory loggerFactory)
    {
        _database = database;
        _logger = loggerFactory.CreateLogger("Apollo.Sqlite");
    }

    public SqliteDataBaseAccessor Create()
    {
        return new SqliteDataBaseAccessor(_database, _logger);
    }
}
