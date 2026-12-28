using Microsoft.Data.Sqlite;
using Sentinel.Api.ContentCatalog;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class ContentLibrarySeederTests
{
    [Fact]
    public async Task SeedAsync_AddsFourPublishedOfflineDocumentsAndIsIdempotent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"sentinel-library-tests-{Guid.NewGuid():N}");
        var data = Path.Combine(root, "data");
        var web = Path.Combine(root, "wwwroot");
        var seed = Path.Combine(web, "library-seed");
        var contentRoot = Path.Combine(data, "content");
        Directory.CreateDirectory(seed);

        try
        {
            foreach (var file in new[]
            {
                "family-preparedness.html", "emergency-kit.html",
                "water-food-safety.html", "power-communications.html",
                "earthquake-safety.html", "flood-safety.html",
                "fire-escape.html", "offline-communications.html"
            })
                await File.WriteAllTextAsync(Path.Combine(seed, file), "<!doctype html><html lang=\"tr\"><p>Offline test document</p></html>");

            var catalog = new SqliteContentCatalogStore(data);
            await catalog.InitializeAsync();
            var storage = new FileSystemContentStorage(contentRoot);

            await ContentLibrarySeeder.SeedAsync(data, storage, web);
            await ContentLibrarySeeder.SeedAsync(data, storage, web);

            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(data, "sentinel.db"),
                Mode = SqliteOpenMode.ReadOnly
            }.ToString());
            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*), COUNT(DISTINCT Id), COUNT(StorageKey), MIN(PublicationStatus),
                       MIN(LicenseCode), MIN(MimeType)
                FROM ContentItems
                WHERE Id LIKE '2b5c72a2-49d5-4f9a-9a1d-%';
                """;
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(8, reader.GetInt32(0));
            Assert.Equal(8, reader.GetInt32(1));
            Assert.Equal(8, reader.GetInt32(2));
            Assert.Equal("published", reader.GetString(3));
            Assert.Equal("CC-BY-4.0", reader.GetString(4));
            Assert.Equal("text/html", reader.GetString(5));
            Assert.Equal(8, Directory.GetFiles(contentRoot, "*.blob").Length);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
