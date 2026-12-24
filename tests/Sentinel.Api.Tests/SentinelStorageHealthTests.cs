using Microsoft.Data.Sqlite;
using Sentinel.Api.Health;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class SentinelStorageHealthTests
{
    [Fact]
    public async Task GetSnapshotAsync_ReportsCatalogCountsAndStorageCapacity()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var data = Path.Combine(root, "data");
            var content = Path.Combine(root, "content");
            Directory.CreateDirectory(content);
            var catalog = new SqliteContentCatalogStore(data);
            await catalog.InitializeAsync();

            await using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = Path.Combine(data, "sentinel.db") }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, FileSizeBytes, CreatedAtUtc, AddedAtUtc)
                    VALUES
                        ($id, 'document', 'Acil durum rehberi', 1234, $now, $now);
                    """;
                command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
                command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
                await command.ExecuteNonQueryAsync();
            }

            var health = new SentinelStorageHealth(data, content);
            var result = await health.GetSnapshotAsync();

            Assert.Equal("ready", result.Status);
            Assert.Equal("ready", result.CatalogStatus);
            Assert.Equal(1, result.ContentItemCount);
            Assert.Equal(1234, result.CatalogPayloadBytes);
            Assert.True(result.StorageDirectoryExists);
            Assert.Equal("content", result.StorageRoot);
            Assert.False(Path.IsPathRooted(result.StorageRoot));
            Assert.True(result.TotalBytes > 0);
            Assert.True(result.AvailableBytes >= 0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GetSnapshotAsync_ReportsMissingStorageDirectoryWithoutCreatingIt()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var data = Path.Combine(root, "data");
            var missingContent = Path.Combine(root, "not-mounted", "content");
            var catalog = new SqliteContentCatalogStore(data);
            await catalog.InitializeAsync();

            var result = await new SentinelStorageHealth(data, missingContent).GetSnapshotAsync();

            Assert.False(result.StorageDirectoryExists);
            Assert.Equal("degraded", result.Status);
            Assert.False(Directory.Exists(missingContent));
            Assert.Equal("ready", result.CatalogStatus);
            Assert.Equal(0, result.ContentItemCount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GetSnapshotAsync_ReportsUnavailableCatalogWithoutExposingFilesystemPath()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var data = Path.Combine(root, "missing-data");
            var content = Path.Combine(root, "content");
            Directory.CreateDirectory(content);

            var result = await new SentinelStorageHealth(data, content).GetSnapshotAsync();

            Assert.Equal("unavailable", result.CatalogStatus);
            Assert.Null(result.ContentItemCount);
            Assert.Equal("degraded", result.Status);
            Assert.DoesNotContain(root, result.StorageRoot, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-storage-health-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
