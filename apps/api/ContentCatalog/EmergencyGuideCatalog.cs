using Microsoft.Data.Sqlite;

namespace Sentinel.Api.ContentCatalog;

public sealed record EmergencyGuideSummary(
    Guid Id,
    string Title,
    string? Summary,
    string? Category,
    string? SourceName,
    string? SourceUri,
    string? LicenseCode,
    long? FileSizeBytes,
    string? MimeType,
    DateTimeOffset? ReviewedAtUtc,
    DateTimeOffset AddedAtUtc);

public sealed record EmergencyGuideCategory(string Name, int ItemCount);

/// <summary>
/// Public, read-only view over explicitly reviewed and published emergency guides.
/// Draft and archived material is never returned.
/// </summary>
public sealed class EmergencyGuideCatalog(string dataDirectory)
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(dataDirectory, "sentinel.db"),
        Mode = SqliteOpenMode.ReadOnly,
        Cache = SqliteCacheMode.Shared,
        Pooling = true
    }.ToString();

    public async Task<IReadOnlyList<EmergencyGuideSummary>> SearchAsync(
        string? query,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT i.Id, i.Title, i.Description, c.Name, i.SourceName, i.SourceUri,
                   i.LicenseCode, i.FileSizeBytes, i.MimeType, i.ReviewedAtUtc, i.AddedAtUtc
            FROM ContentItems i
            LEFT JOIN ContentCategories c ON c.Id = i.CategoryId
            WHERE i.ContentType = 'guide'
              AND i.PublicationStatus = 'published'
              AND i.ReviewedAtUtc IS NOT NULL
              AND ($query IS NULL OR
                   i.Title LIKE $pattern ESCAPE '\' OR
                   COALESCE(i.Description, '') LIKE $pattern ESCAPE '\' OR
                   COALESCE(c.Name, '') LIKE $pattern ESCAPE '\')
            ORDER BY i.AddedAtUtc DESC, i.Id ASC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$query", string.IsNullOrWhiteSpace(query) ? DBNull.Value : query.Trim());
        object pattern = string.IsNullOrWhiteSpace(query)
            ? DBNull.Value
            : "%" + query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        command.Parameters.AddWithValue("$pattern", pattern);
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 50));

        var results = new List<EmergencyGuideSummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            results.Add(ReadSummary(reader));
        return results;
    }

    public async Task<EmergencyGuideSummary?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT i.Id, i.Title, i.Description, c.Name, i.SourceName, i.SourceUri,
                   i.LicenseCode, i.FileSizeBytes, i.MimeType, i.ReviewedAtUtc, i.AddedAtUtc
            FROM ContentItems i
            LEFT JOIN ContentCategories c ON c.Id = i.CategoryId
            WHERE i.Id = $id
              AND i.ContentType = 'guide'
              AND i.PublicationStatus = 'published'
              AND i.ReviewedAtUtc IS NOT NULL
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadSummary(reader) : null;
    }

    public async Task<IReadOnlyList<EmergencyGuideCategory>> GetCategoriesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.Name, COUNT(i.Id)
            FROM ContentCategories c
            INNER JOIN ContentItems i ON i.CategoryId = c.Id
            WHERE i.ContentType = 'guide'
              AND i.PublicationStatus = 'published'
              AND i.ReviewedAtUtc IS NOT NULL
            GROUP BY c.Id, c.Name
            ORDER BY c.Name COLLATE NOCASE;
            """;
        var results = new List<EmergencyGuideCategory>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            results.Add(new EmergencyGuideCategory(reader.GetString(0), reader.GetInt32(1)));
        return results;
    }

    private static EmergencyGuideSummary ReadSummary(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? null : reader.GetInt64(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : DateTimeOffset.Parse(reader.GetString(9)),
            DateTimeOffset.Parse(reader.GetString(10)));
}
