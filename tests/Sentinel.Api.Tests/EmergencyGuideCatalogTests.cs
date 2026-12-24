using Microsoft.Data.Sqlite;
using Sentinel.Api.ContentCatalog;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class EmergencyGuideCatalogTests
{
    [Fact]
    public async Task SearchAsync_ReturnsOnlyReviewedPublishedGuides()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);
            await store.InitializeAsync();
            var categoryId = Guid.NewGuid();
            var publishedId = Guid.NewGuid();
            var draftId = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow.ToString("O");

            await using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "sentinel.db") }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO ContentCategories (Id, Name, CreatedAtUtc)
                    VALUES ($category, 'Deprem', $now);
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, Description, CategoryId, SourceName, SourceUri,
                         LicenseCode, CreatedAtUtc, AddedAtUtc, PublicationStatus, ReviewedAtUtc)
                    VALUES
                        ($published, 'guide', 'Deprem sonrası ilk adımlar', 'Güvenli alan ve bilgi',
                         $category, 'AFAD', 'https://www.afad.gov.tr/', 'official-source',
                         $now, $now, 'published', $now);
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, CreatedAtUtc, AddedAtUtc, PublicationStatus)
                    VALUES
                        ($draft, 'guide', 'Taslak yangın rehberi', $now, $now, 'draft');
                    """;
                command.Parameters.AddWithValue("$category", categoryId.ToString("D"));
                command.Parameters.AddWithValue("$published", publishedId.ToString("D"));
                command.Parameters.AddWithValue("$draft", draftId.ToString("D"));
                command.Parameters.AddWithValue("$now", now);
                await command.ExecuteNonQueryAsync();
            }

            var catalog = new EmergencyGuideCatalog(root);
            var results = await catalog.SearchAsync("deprem", 20);

            var guide = Assert.Single(results);
            Assert.Equal(publishedId, guide.Id);
            Assert.Equal("Deprem", guide.Category);
            Assert.Equal("AFAD", guide.SourceName);
            Assert.NotNull(guide.ReviewedAtUtc);
            Assert.DoesNotContain(results, item => item.Id == draftId);

            var categories = await catalog.GetCategoriesAsync();
            var category = Assert.Single(categories);
            Assert.Equal("Deprem", category.Name);
            Assert.Equal(1, category.ItemCount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GetAsync_DoesNotExposeDraftOrUnreviewedGuide()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);
            await store.InitializeAsync();
            var draftId = Guid.NewGuid();

            await using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "sentinel.db") }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, CreatedAtUtc, AddedAtUtc, PublicationStatus)
                    VALUES ($id, 'guide', 'İncelenmemiş rehber', $now, $now, 'published');
                    """;
                command.Parameters.AddWithValue("$id", draftId.ToString("D"));
                command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
                await command.ExecuteNonQueryAsync();
            }

            var result = await new EmergencyGuideCatalog(root).GetAsync(draftId);

            Assert.Null(result);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SearchAsync_MatchesCategoryName()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);
            await store.InitializeAsync();
            var categoryId = Guid.NewGuid();
            var guideId = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow.ToString("O");

            await using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "sentinel.db") }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO ContentCategories (Id, Name, CreatedAtUtc)
                    VALUES ($category, 'Temiz Su', $now);
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, Description, CategoryId, CreatedAtUtc, AddedAtUtc,
                         PublicationStatus, ReviewedAtUtc)
                    VALUES
                        ($guide, 'guide', 'Su kaynaklarını değerlendirme', 'Güvenli suya erişim',
                         $category, $now, $now, 'published', $now);
                    """;
                command.Parameters.AddWithValue("$category", categoryId.ToString("D"));
                command.Parameters.AddWithValue("$guide", guideId.ToString("D"));
                command.Parameters.AddWithValue("$now", now);
                await command.ExecuteNonQueryAsync();
            }

            var results = await new EmergencyGuideCatalog(root).SearchAsync("temiz su", 20);

            var guide = Assert.Single(results);
            Assert.Equal(guideId, guide.Id);
            Assert.Equal("Temiz Su", guide.Category);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-emergency-guides-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
