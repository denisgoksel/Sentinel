using Microsoft.Data.Sqlite;

namespace Sentinel.Api.Health;

/// <summary>
/// Read-only snapshot of the configured content storage and catalog.
/// Absolute filesystem paths are deliberately not returned to network clients.
/// </summary>
public sealed class SentinelStorageHealth(string dataDirectory, string contentDirectory)
{
    public async Task<StorageHealthSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var fullContentPath = Path.GetFullPath(contentDirectory);
        var root = Path.GetPathRoot(fullContentPath);
        long? totalBytes = null;
        long? availableBytes = null;
        var volumeStatus = "unavailable";

        if (!string.IsNullOrWhiteSpace(root))
        {
            try
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    totalBytes = drive.TotalSize;
                    availableBytes = drive.AvailableFreeSpace;
                    volumeStatus = "ready";
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                volumeStatus = "unavailable";
            }
        }

        long? contentCount = null;
        long? catalogPayloadBytes = null;
        var catalogStatus = "unavailable";
        try
        {
            var databasePath = Path.Combine(dataDirectory, "sentinel.db");
            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly }.ToString());
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*), COALESCE(SUM(FileSizeBytes), 0)
                FROM ContentItems;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                contentCount = reader.GetInt64(0);
                catalogPayloadBytes = reader.GetInt64(1);
                catalogStatus = "ready";
            }
        }
        catch (Exception exception) when (
            exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            catalogStatus = "unavailable";
        }

        var storageDirectoryExists = Directory.Exists(fullContentPath);
        var overallStatus = storageDirectoryExists && volumeStatus == "ready" && catalogStatus == "ready"
            ? "ready"
            : "degraded";

        return new StorageHealthSnapshot(
            overallStatus,
            Path.GetFileName(Path.TrimEndingDirectorySeparator(fullContentPath)),
            storageDirectoryExists,
            volumeStatus,
            totalBytes,
            availableBytes,
            contentCount,
            catalogPayloadBytes,
            catalogStatus,
            DateTimeOffset.UtcNow);
    }
}

public sealed record StorageHealthSnapshot(
    string Status,
    string StorageRoot,
    bool StorageDirectoryExists,
    string VolumeStatus,
    long? TotalBytes,
    long? AvailableBytes,
    long? ContentItemCount,
    long? CatalogPayloadBytes,
    string CatalogStatus,
    DateTimeOffset CheckedAtUtc);
