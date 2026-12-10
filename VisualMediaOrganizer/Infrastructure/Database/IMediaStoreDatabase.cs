using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Where the media store's database lives: its connection and the destination of backups.</summary>
public interface IMediaStoreDatabase : IDatabaseConnectionConfiguration
{
    /// <summary>The destination of a backup at <paramref name="backupPath"/>; once the backup ran, it exists there.</summary>
    IDatabaseConnectionConfiguration CreateBackupTarget(string backupPath);
}
