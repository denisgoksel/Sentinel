using Microsoft.Data.Sqlite;

namespace Sentinel.Api.ContentCatalog;

/// <summary>
/// Idempotently seeds original SENTINEL-authored offline reference sheets.
/// Binary payloads are stored through IContentFileStorage; only metadata is stored in SQLite.
/// Existing catalog rows and all messaging data are left untouched.
/// </summary>
public static class ContentLibrarySeeder
{
    private static readonly Guid PreparednessCategoryId = Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000001");
    private static readonly Guid HouseholdCategoryId = Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000002");

    private static readonly SeedItem[] Items =
    [
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000101"), "Afet öncesi aile hazırlık planı",
            "Aile iletişim zinciri, buluşma noktaları, görev paylaşımı ve belge hazırlığı için çevrimdışı kontrol listesi.",
            "family-preparedness.html", PreparednessCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000102"), "Acil durum çantası kontrol listesi",
            "Hane ihtiyaçlarına göre uyarlanabilecek temel malzeme ve periyodik kontrol listesi.",
            "emergency-kit.html", PreparednessCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000103"), "Evde su ve gıda güvenliği",
            "İçme suyu saklama, gıda güvenliği, etiketleme ve stok döndürme için temel hatırlatmalar.",
            "water-food-safety.html", HouseholdCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000104"), "Elektrik ve iletişim kesintisi hazırlığı",
            "Elektrik kesintisi, telefon şarjı, aydınlatma ve haberleşme için güvenli hazırlık notları.",
            "power-communications.html", HouseholdCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000105"), "Deprem öncesi, sırası ve sonrasında güvenlik",
            "Deprem hazırlığı ve güvenli davranışlar için temel hatırlatmalar.",
            "earthquake-safety.html", PreparednessCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000106"), "Sel ve su baskınında güvenlik",
            "Sel öncesi hazırlık ve su baskınında güvenli hareket.",
            "flood-safety.html", PreparednessCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000107"), "Yangın anında tahliye ve ev güvenliği",
            "Yangın fark edildiğinde güvenli tahliye için temel hatırlatmalar.",
            "fire-escape.html", PreparednessCategoryId),
        new(Guid.Parse("2b5c72a2-49d5-4f9a-9a1d-000000000108"), "İnternet ve şebeke kesintisinde haberleşme",
            "Yerel iletişim ve bilgi paylaşımı için hazırlık.",
            "offline-communications.html", HouseholdCategoryId)
    ];

    public static async Task SeedAsync(
        string dataDirectory,
        IContentFileStorage storage,
        string webRoot,
        CancellationToken cancellationToken = default)
    {
        var databasePath = Path.Combine(dataDirectory, "sentinel.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
            ForeignKeys = true
        }.ToString();

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow.ToString("O");

        await using (var categories = connection.CreateCommand())
        {
            categories.CommandText = """
                INSERT OR IGNORE INTO ContentCategories (Id, Name, Description, CreatedAtUtc)
                VALUES ($preparedness, 'Afet Hazırlığı', 'Afet öncesi planlama ve hazırlık kaynakları.', $now);
                INSERT OR IGNORE INTO ContentCategories (Id, Name, Description, CreatedAtUtc)
                VALUES ($household, 'Temel Yaşam', 'Su, gıda, enerji ve haberleşme hazırlığı.', $now);
                """;
            categories.Parameters.AddWithValue("$preparedness", PreparednessCategoryId.ToString("D"));
            categories.Parameters.AddWithValue("$household", HouseholdCategoryId.ToString("D"));
            categories.Parameters.AddWithValue("$now", now);
            await categories.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var item in Items)
        {
            await using var exists = connection.CreateCommand();
            exists.CommandText = "SELECT 1 FROM ContentItems WHERE Id = $id LIMIT 1;";
            exists.Parameters.AddWithValue("$id", item.Id.ToString("D"));
            if (await exists.ExecuteScalarAsync(cancellationToken) is not null)
                continue;

            var sourcePath = Path.Combine(webRoot, "library-seed", item.FileName);
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException("A bundled library seed document is missing.", sourcePath);

            StoredContentFile? stored = null;
            try
            {
                await using (var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read,
                    FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    stored = await storage.SaveAsync(source, cancellationToken);
                }

                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                await using var insert = connection.CreateCommand();
                insert.Transaction = (SqliteTransaction)transaction;
                insert.CommandText = """
                    INSERT INTO ContentItems
                    (Id, ContentType, Title, Description, CategoryId, StorageKey, SourceName, SourceUri,
                     LicenseCode, LicenseUri, FileSizeBytes, MimeType, Sha256, ContentVersion,
                     PublicationStatus, ReviewedAtUtc, CreatedAtUtc, AddedAtUtc)
                    VALUES
                    ($id, 'document', $title, $description, $category, $storage, 'SENTINEL Projesi',
                     'https://github.com/denisgoksel/Sentinel',
                     'CC-BY-4.0', 'https://creativecommons.org/licenses/by/4.0/',
                     $length, 'text/html', $sha, 1, 'published', $now, $now, $now);
                    """;
                insert.Parameters.AddWithValue("$id", item.Id.ToString("D"));
                insert.Parameters.AddWithValue("$title", item.Title);
                insert.Parameters.AddWithValue("$description", item.Description);
                insert.Parameters.AddWithValue("$category", item.CategoryId.ToString("D"));
                insert.Parameters.AddWithValue("$storage", stored.StorageKey);
                insert.Parameters.AddWithValue("$length", stored.LengthBytes);
                insert.Parameters.AddWithValue("$sha", stored.Sha256);
                insert.Parameters.AddWithValue("$now", now);
                await insert.ExecuteNonQueryAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                if (stored is not null)
                {
                    try { await storage.DeleteAsync(stored.StorageKey, CancellationToken.None); }
                    catch (Exception) { /* Preserve the original seed failure. */ }
                }
                throw;
            }
        }
    }

    private sealed record SeedItem(Guid Id, string Title, string Description, string FileName, Guid CategoryId);
}
