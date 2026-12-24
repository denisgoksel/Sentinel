using Microsoft.Data.Sqlite;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class SqliteContentCatalogStoreTests
{
    [Fact]
    public async Task InitializeAsync_CreatesCatalogTablesAndIndexesInSharedDatabase()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var messageStore = new SqliteMessageStore(root);
            await messageStore.InitializeAsync();

            var catalogStore = new SqliteContentCatalogStore(root);
            await catalogStore.InitializeAsync();

            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(root, "sentinel.db"),
                    ForeignKeys = true
                }.ToString());
            await connection.OpenAsync();

            var tables = await ReadNamesAsync(connection,
                "SELECT name FROM sqlite_master WHERE type = 'table';");
            Assert.Contains("Messages", tables);
            Assert.Contains("Devices", tables);
            Assert.Contains("ContentItems", tables);
            Assert.Contains("ContentCategories", tables);
            Assert.Contains("ContentTags", tables);
            Assert.Contains("ContentItemTags", tables);

            var indexes = await ReadNamesAsync(connection,
                "SELECT name FROM sqlite_master WHERE type = 'index';");
            Assert.Contains("IX_ContentItems_ContentType_AddedAtUtc", indexes);
            Assert.Contains("IX_ContentItems_CategoryId_AddedAtUtc", indexes);
            Assert.Contains("IX_ContentItems_Title", indexes);
            Assert.Contains("IX_ContentItemTags_TagId_ContentId", indexes);
            Assert.Contains("IX_ContentItems_StorageKey", indexes);

            var contentColumns = await ReadNamesAsync(connection, "SELECT name FROM pragma_table_info('ContentItems');");
            Assert.Contains("StorageKey", contentColumns);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task InitializeAsync_IsIdempotent()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);

            await store.InitializeAsync();
            await store.InitializeAsync();

            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(root, "sentinel.db")
                }.ToString());
            await connection.OpenAsync();

            var count = await ScalarLongAsync(connection,
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name LIKE 'Content%';");
            Assert.Equal(4, count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CatalogSchema_EnforcesMetadataConstraintsAndRelationships()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);
            await store.InitializeAsync();

            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(root, "sentinel.db"),
                    ForeignKeys = true
                }.ToString());
            await connection.OpenAsync();

            var categoryId = Guid.NewGuid().ToString("D");
            var contentId = Guid.NewGuid().ToString("D");
            var tagId = Guid.NewGuid().ToString("D");
            var now = DateTimeOffset.UtcNow.ToString("O");

            await ExecuteAsync(connection, """
                INSERT INTO ContentCategories (Id, Name, Description, CreatedAtUtc)
                VALUES ($id, 'Acil Durum', NULL, $now);
                INSERT INTO ContentItems
                    (Id, ContentType, Title, CategoryId, FileSizeBytes, Sha256,
                     ContentVersion, CreatedAtUtc, AddedAtUtc)
                VALUES
                    ($contentId, 'guide', 'Deprem Rehberi', $categoryId, 1024,
                     'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                     1, $now, $now);
                INSERT INTO ContentTags (Id, Name, CreatedAtUtc)
                VALUES ($tagId, 'deprem', $now);
                INSERT INTO ContentItemTags (ContentId, TagId, CreatedAtUtc)
                VALUES ($contentId, $tagId, $now);
                """,
                ("$id", categoryId),
                ("$contentId", contentId),
                ("$categoryId", categoryId),
                ("$tagId", tagId),
                ("$now", now));

            await ExecuteAsync(connection,
                "DELETE FROM ContentCategories WHERE Id = $id;",
                ("$id", categoryId));

            var categoryAfterDelete = await ScalarStringAsync(connection,
                "SELECT CategoryId FROM ContentItems WHERE Id = $id;",
                ("$id", contentId));
            Assert.Null(categoryAfterDelete);

            var tagLinks = await ScalarLongAsync(connection,
                "SELECT COUNT(*) FROM ContentItemTags WHERE ContentId = $id;",
                ("$id", contentId));
            Assert.Equal(1, tagLinks);

            await Assert.ThrowsAsync<SqliteException>(() =>
                ExecuteAsync(connection, """
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, CreatedAtUtc, AddedAtUtc, FileSizeBytes)
                    VALUES ($id, 'document', 'Geçersiz boyut', $now, $now, -1);
                    """,
                    ("$id", Guid.NewGuid().ToString("D")),
                    ("$now", now)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

 
    [Fact]
    public async Task InitializeAsync_AddsStorageKeyToExistingCatalogWithoutLosingRows()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteContentCatalogStore(root);
            await store.InitializeAsync();

            await using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(root, "sentinel.db")
                }.ToString()))
            {
                await connection.OpenAsync();
                await ExecuteAsync(connection, """
                    INSERT INTO ContentItems
                        (Id, ContentType, Title, CreatedAtUtc, AddedAtUtc)
                    VALUES ($id, 'document', 'Mevcut kayıt', $now, $now);
                    DROP INDEX IX_ContentItems_StorageKey;
                    ALTER TABLE ContentItems DROP COLUMN StorageKey;
                    """,
                    ("$id", Guid.NewGuid().ToString("D")),
                    ("$now", DateTimeOffset.UtcNow.ToString("O")));
            }

            await store.InitializeAsync();

            await using var verify = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(root, "sentinel.db")
                }.ToString());
            await verify.OpenAsync();

            var columns = await ReadNamesAsync(verify, "SELECT name FROM pragma_table_info('ContentItems');");
            Assert.Contains("StorageKey", columns);
            Assert.Equal(1, await ScalarLongAsync(verify,
                "SELECT COUNT(*) FROM ContentItems WHERE Title = 'Mevcut kayıt';"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task<string[]> ReadNamesAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            values.Add(reader.GetString(0));
        return values.ToArray();
    }

    private static async Task<long> ScalarLongAsync(
        SqliteConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        return (long)(await command.ExecuteScalarAsync() ?? 0L);
    }

    private static async Task<string?> ScalarStringAsync(
        SqliteConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        return await command.ExecuteScalarAsync() as string;
    }

    private static async Task ExecuteAsync(
        SqliteConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        await command.ExecuteNonQueryAsync();
    }

    private static void AddParameters(
        SqliteCommand command,
        IEnumerable<(string Name, object Value)> parameters)
    {
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-catalog-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
