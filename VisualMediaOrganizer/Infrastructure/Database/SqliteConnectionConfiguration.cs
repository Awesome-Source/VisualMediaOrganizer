using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>A plain connection configuration, e.g. for a backup destination.</summary>
public sealed record SqliteConnectionConfiguration(string ConnectionString) : IDatabaseConnectionConfiguration;
