using Microsoft.Data.Sqlite;

namespace Sentinel.Api.Persistence;

/// <summary>
/// Creates the shared content-catalog schema in the existing SENTINEL database.
/// This class deliberately exposes no network/API write operations. Binary payloads
/// are handled by the separate IContentFileStorage abstraction.
/// </summary>
public sealed class SqliteContentCatalogStore
{
    private readonly string _connectionString;

    public SqliteContentCatalogStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        Directory.CreateDirectory(dataDirectory);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "sentinel.db"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
            ForeignKeys = true
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS ContentCategories (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE
                    CHECK (length(trim(Name)) BETWEEN 1 AND 100),
                Description TEXT NULL
                    CHECK (Description IS NULL OR length(Description) <= 1000),
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ContentItems (
                Id TEXT NOT NULL PRIMARY KEY,
                ContentType TEXT NOT NULL
                    CHECK (length(trim(ContentType)) BETWEEN 1 AND 40),
                Title TEXT NOT NULL
                    CHECK (length(trim(Title)) BETWEEN 1 AND 200),
                Description TEXT NULL
                    CHECK (Description IS NULL OR length(Description) <= 4000),
                CategoryId TEXT NULL,
                StorageKey TEXT NULL,
                SourceName TEXT NULL
                    CHECK (SourceName IS NULL OR length(SourceName) <= 200),
                SourceUri TEXT NULL
                    CHECK (SourceUri IS NULL OR length(SourceUri) <= 2048),
                LicenseCode TEXT NULL
                    CHECK (LicenseCode IS NULL OR length(LicenseCode) <= 100),
                LicenseUri TEXT NULL
                    CHECK (LicenseUri IS NULL OR length(LicenseUri) <= 2048),
                FileSizeBytes INTEGER NULL
                    CHECK (FileSizeBytes IS NULL OR FileSizeBytes >= 0),
                MimeType TEXT NULL
                    CHECK (MimeType IS NULL OR length(MimeType) <= 255),
                Sha256 TEXT NULL
                    CHECK (Sha256 IS NULL OR
                           (length(Sha256) = 64 AND Sha256 NOT GLOB '*[^0-9a-f]*')),
                ContentVersion INTEGER NOT NULL DEFAULT 1
                    CHECK (ContentVersion >= 1),
                PublicationStatus TEXT NOT NULL DEFAULT 'draft'
                    CHECK (PublicationStatus IN ('draft', 'published', 'archived')),
                ReviewedAtUtc TEXT NULL,
                CreatedAtUtc TEXT NOT NULL,
                AddedAtUtc TEXT NOT NULL,
                FOREIGN KEY (CategoryId) REFERENCES ContentCategories(Id)
                    ON DELETE SET NULL
            );

            CREATE TABLE IF NOT EXISTS ContentTags (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE
                    CHECK (length(trim(Name)) BETWEEN 1 AND 60),
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ContentItemTags (
                ContentId TEXT NOT NULL,
                TagId TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                PRIMARY KEY (ContentId, TagId),
                FOREIGN KEY (ContentId) REFERENCES ContentItems(Id)
                    ON DELETE CASCADE,
                FOREIGN KEY (TagId) REFERENCES ContentTags(Id)
                    ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_ContentItems_ContentType_AddedAtUtc
                ON ContentItems (ContentType, AddedAtUtc DESC, Id);

            CREATE INDEX IF NOT EXISTS IX_ContentItems_CategoryId_AddedAtUtc
                ON ContentItems (CategoryId, AddedAtUtc DESC, Id);

            CREATE INDEX IF NOT EXISTS IX_ContentItems_Title
                ON ContentItems (Title COLLATE NOCASE);

            CREATE INDEX IF NOT EXISTS IX_ContentItemTags_TagId_ContentId
                ON ContentItemTags (TagId, ContentId);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);

        // Additive migration for databases created before S1-04.
        await using var columnsCommand = connection.CreateCommand();
        columnsCommand.CommandText = "PRAGMA table_info(ContentItems);";
        var hasStorageKey = false;
        await using (var reader = await columnsCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), "StorageKey", StringComparison.OrdinalIgnoreCase))
                {
                    hasStorageKey = true;
                    break;
                }
            }
        }

        if (!hasStorageKey)
        {
            await using var migration = connection.CreateCommand();
            migration.CommandText = "ALTER TABLE ContentItems ADD COLUMN StorageKey TEXT NULL;";
            await migration.ExecuteNonQueryAsync(cancellationToken);
        }

        // Additive publication workflow fields. Existing catalog rows remain drafts
        // until an operator has reviewed and deliberately published them.
        var hasPublicationStatus = false;
        await using (var publicationColumns = connection.CreateCommand())
        {
            publicationColumns.CommandText = "PRAGMA table_info(ContentItems);";
            await using var reader = await publicationColumns.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), "PublicationStatus", StringComparison.OrdinalIgnoreCase))
                {
                    hasPublicationStatus = true;
                    break;
                }
            }
        }

        if (!hasPublicationStatus)
        {
            await using var publicationMigration = connection.CreateCommand();
            publicationMigration.CommandText = """
                ALTER TABLE ContentItems
                ADD COLUMN PublicationStatus TEXT NOT NULL DEFAULT 'draft'
                    CHECK (PublicationStatus IN ('draft', 'published', 'archived'));
                """;
            await publicationMigration.ExecuteNonQueryAsync(cancellationToken);
        }

        var hasReviewedAt = false;
        await using (var reviewColumns = connection.CreateCommand())
        {
            reviewColumns.CommandText = "PRAGMA table_info(ContentItems);";
            await using var reader = await reviewColumns.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), "ReviewedAtUtc", StringComparison.OrdinalIgnoreCase))
                {
                    hasReviewedAt = true;
                    break;
                }
            }
        }

        if (!hasReviewedAt)
        {
            await using var reviewMigration = connection.CreateCommand();
            reviewMigration.CommandText = "ALTER TABLE ContentItems ADD COLUMN ReviewedAtUtc TEXT NULL;";
            await reviewMigration.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var publicationIndex = connection.CreateCommand();
        publicationIndex.CommandText = """
            CREATE INDEX IF NOT EXISTS IX_ContentItems_Publication_ContentType_AddedAtUtc
                ON ContentItems (PublicationStatus, ContentType, AddedAtUtc DESC, Id);
            """;
        await publicationIndex.ExecuteNonQueryAsync(cancellationToken);

        await using var indexCommand = connection.CreateCommand();
        indexCommand.CommandText = """
            CREATE UNIQUE INDEX IF NOT EXISTS IX_ContentItems_StorageKey
                ON ContentItems (StorageKey)
                WHERE StorageKey IS NOT NULL;
            """;
        await indexCommand.ExecuteNonQueryAsync(cancellationToken);
    }
}
