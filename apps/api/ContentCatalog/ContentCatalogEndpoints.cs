using System.Text;
using Microsoft.Data.Sqlite;

namespace Sentinel.Api.ContentCatalog;

/// <summary>
/// Public read-only catalog API. Only deliberately published items are visible.
/// Upload, edit and delete routes are intentionally not implemented.
/// </summary>
public static class ContentCatalogEndpoints
{
    public static void Map(WebApplication app, string dataDirectory)
    {
        app.MapGet("/api/content/categories", async (HttpContext context) =>
        {
            try
            {
                await using var connection = await OpenReadOnlyAsync(dataDirectory, context.RequestAborted);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT c.Id, c.Name, c.Description, COUNT(i.Id) AS ItemCount
                    FROM ContentCategories c
                    LEFT JOIN ContentItems i
                      ON i.CategoryId = c.Id AND i.PublicationStatus = 'published'
                    GROUP BY c.Id, c.Name, c.Description
                    ORDER BY c.Name COLLATE NOCASE, c.Id;
                    """;
                var items = new List<object>();
                await using var reader = await command.ExecuteReaderAsync(context.RequestAborted);
                while (await reader.ReadAsync(context.RequestAborted))
                    items.Add(new { id = reader.GetString(0), name = reader.GetString(1),
                        description = reader.IsDBNull(2) ? null : reader.GetString(2),
                        itemCount = reader.GetInt32(3) });
                return Results.Ok(items);
            }
            catch (SqliteException)
            {
                return CatalogUnavailable();
            }
        });

        app.MapGet("/api/content", async (
            string? q, string? type, Guid? categoryId, string? tag, int? limit, string? before,
            HttpContext context) =>
        {
            if (q?.Length > 120 || q?.Any(char.IsControl) == true ||
                type?.Length > 40 || type?.Any(char.IsControl) == true ||
                tag?.Length > 60 || tag?.Any(char.IsControl) == true ||
                limit is < 1 or > 50)
                return Results.BadRequest(new { error = "invalid_catalog_query" });

            string? cursorDate = null;
            string? cursorId = null;
            if (!string.IsNullOrWhiteSpace(before))
            {
                try
                {
                    var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(before));
                    var split = decoded.Split('\n', 2);
                    if (split.Length != 2 || !DateTimeOffset.TryParse(split[0], out _) ||
                        !Guid.TryParse(split[1], out _))
                        return Results.BadRequest(new { error = "invalid_cursor" });
                    cursorDate = split[0];
                    cursorId = Guid.Parse(split[1]).ToString("D");
                }
                catch (FormatException)
                {
                    return Results.BadRequest(new { error = "invalid_cursor" });
                }
            }

            try
            {
                await using var connection = await OpenReadOnlyAsync(dataDirectory, context.RequestAborted);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT i.Id, i.ContentType, i.Title, i.Description, i.CategoryId,
                           c.Name, i.SourceName, i.SourceUri, i.LicenseCode, i.LicenseUri,
                           i.FileSizeBytes, i.MimeType, i.ContentVersion, i.CreatedAtUtc, i.AddedAtUtc,
                           i.StorageKey IS NOT NULL,
                           COALESCE((SELECT group_concat(t.Name, char(31)) FROM ContentItemTags it INNER JOIN ContentTags t ON t.Id = it.TagId WHERE it.ContentId = i.Id), '')
                    FROM ContentItems i
                    LEFT JOIN ContentCategories c ON c.Id = i.CategoryId
                    WHERE i.PublicationStatus = 'published'
                      AND ($q IS NULL OR i.Title LIKE $pattern ESCAPE '\'
                           OR COALESCE(i.Description, '') LIKE $pattern ESCAPE '\\')
                      AND ($type IS NULL OR i.ContentType = $type)
                      AND ($categoryId IS NULL OR i.CategoryId = $categoryId)
                      AND ($tag IS NULL OR EXISTS (
                          SELECT 1 FROM ContentItemTags it
                          INNER JOIN ContentTags t ON t.Id = it.TagId
                          WHERE it.ContentId = i.Id AND t.Name = $tag COLLATE NOCASE))
                      AND ($cursorDate IS NULL OR i.AddedAtUtc < $cursorDate
                           OR (i.AddedAtUtc = $cursorDate AND i.Id > $cursorId))
                    ORDER BY i.AddedAtUtc DESC, i.Id ASC
                    LIMIT $take;
                    """;
                var trimmedQuery = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
                command.Parameters.AddWithValue("$q", (object?)trimmedQuery ?? DBNull.Value);
                var pattern = trimmedQuery is null ? null :
                    "%" + trimmedQuery.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                command.Parameters.AddWithValue("$pattern", (object?)pattern ?? DBNull.Value);
                command.Parameters.AddWithValue("$type", (object?)(string.IsNullOrWhiteSpace(type) ? null : type.Trim()) ?? DBNull.Value);
                command.Parameters.AddWithValue("$categoryId", (object?)(categoryId?.ToString("D")) ?? DBNull.Value);
                command.Parameters.AddWithValue("$tag", (object?)(string.IsNullOrWhiteSpace(tag) ? null : tag.Trim()) ?? DBNull.Value);
                command.Parameters.AddWithValue("$cursorDate", (object?)cursorDate ?? DBNull.Value);
                command.Parameters.AddWithValue("$cursorId", (object?)cursorId ?? DBNull.Value);
                var pageSize = limit ?? 20;
                command.Parameters.AddWithValue("$take", pageSize + 1);

                var rows = new List<CatalogRow>();
                await using (var reader = await command.ExecuteReaderAsync(context.RequestAborted))
                {
                    while (await reader.ReadAsync(context.RequestAborted))
                    {
                        rows.Add(new CatalogRow(
                            reader.GetString(0), reader.GetString(1), reader.GetString(2),
                            reader.IsDBNull(3) ? null : reader.GetString(3),
                            reader.IsDBNull(4) ? null : reader.GetString(4),
                            reader.IsDBNull(5) ? null : reader.GetString(5),
                            reader.IsDBNull(6) ? null : reader.GetString(6),
                            reader.IsDBNull(7) ? null : reader.GetString(7),
                            reader.IsDBNull(8) ? null : reader.GetString(8),
                            reader.IsDBNull(9) ? null : reader.GetString(9),
                            reader.IsDBNull(10) ? (long?)null : reader.GetInt64(10),
                            reader.IsDBNull(11) ? null : reader.GetString(11),
                            reader.GetInt32(12), reader.GetString(13), reader.GetString(14),
                            reader.GetBoolean(15), reader.GetString(16)));
                    }
                }

                var hasMore = rows.Count > pageSize;
                if (hasMore) rows.RemoveAt(rows.Count - 1);
                var items = rows.Select(row => new
                {
                    id = row.Id, contentType = row.ContentType, title = row.Title,
                    description = row.Description, categoryId = row.CategoryId, category = row.Category,
                    tags = row.Tags.Length == 0 ? Array.Empty<string>() : row.Tags.Split((char)31), sourceName = row.SourceName, sourceUri = row.SourceUri,
                    licenseCode = row.LicenseCode, licenseUri = row.LicenseUri,
                    fileSizeBytes = row.FileSizeBytes, mimeType = row.MimeType,
                    contentVersion = row.ContentVersion, createdAtUtc = row.CreatedAtUtc,
                    addedAtUtc = row.AddedAtUtc, hasFile = row.HasFile
                }).ToArray();
                var nextCursor = hasMore && rows.Count > 0
                    ? Convert.ToBase64String(Encoding.UTF8.GetBytes(rows[^1].AddedAtUtc + "\n" + rows[^1].Id))
                    : null;
                return Results.Ok(new { items, nextCursor, hasMore });
            }
            catch (SqliteException)
            {
                return CatalogUnavailable();
            }
        });

        app.MapGet("/api/content/{id:guid}", async (Guid id, HttpContext context) =>
        {
            if (id == Guid.Empty) return Results.BadRequest(new { error = "invalid_content_id" });
            try
            {
                await using var connection = await OpenReadOnlyAsync(dataDirectory, context.RequestAborted);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT i.Id, i.ContentType, i.Title, i.Description, i.CategoryId, c.Name,
                           i.SourceName, i.SourceUri, i.LicenseCode, i.LicenseUri, i.FileSizeBytes,
                           i.MimeType, i.ContentVersion, i.CreatedAtUtc, i.AddedAtUtc,
                           i.StorageKey IS NOT NULL,
                           COALESCE((SELECT group_concat(t.Name, char(31)) FROM ContentItemTags it INNER JOIN ContentTags t ON t.Id = it.TagId WHERE it.ContentId = i.Id), '')
                    FROM ContentItems i LEFT JOIN ContentCategories c ON c.Id = i.CategoryId
                    WHERE i.Id = $id AND i.PublicationStatus = 'published' LIMIT 1;
                    """;
                command.Parameters.AddWithValue("$id", id.ToString("D"));
                await using var reader = await command.ExecuteReaderAsync(context.RequestAborted);
                if (!await reader.ReadAsync(context.RequestAborted))
                    return Results.NotFound(new { error = "content_not_found" });
                return Results.Ok(new
                {
                    id = reader.GetString(0), contentType = reader.GetString(1), title = reader.GetString(2),
                    description = reader.IsDBNull(3) ? null : reader.GetString(3),
                    categoryId = reader.IsDBNull(4) ? null : reader.GetString(4),
                    category = reader.IsDBNull(5) ? null : reader.GetString(5),
                    sourceName = reader.IsDBNull(6) ? null : reader.GetString(6),
                    sourceUri = reader.IsDBNull(7) ? null : reader.GetString(7),
                    licenseCode = reader.IsDBNull(8) ? null : reader.GetString(8),
                    licenseUri = reader.IsDBNull(9) ? null : reader.GetString(9),
                    fileSizeBytes = reader.IsDBNull(10) ? (long?)null : reader.GetInt64(10),
                    mimeType = reader.IsDBNull(11) ? null : reader.GetString(11),
                    contentVersion = reader.GetInt32(12), createdAtUtc = reader.GetString(13),
                    addedAtUtc = reader.GetString(14), hasFile = reader.GetBoolean(15),
                    tags = reader.GetString(16).Length == 0 ? Array.Empty<string>() : reader.GetString(16).Split((char)31)
                });
            }
            catch (SqliteException)
            {
                return CatalogUnavailable();
            }
        });
    }

    private static async Task<SqliteConnection> OpenReadOnlyAsync(string dataDirectory, CancellationToken token)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "sentinel.db"),
            Mode = SqliteOpenMode.ReadOnly, Cache = SqliteCacheMode.Shared, Pooling = true
        }.ToString());
        try { await connection.OpenAsync(token); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }

    private static IResult CatalogUnavailable() =>
        Results.Problem(title: "Content catalog is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private sealed record CatalogRow(
        string Id, string ContentType, string Title, string? Description, string? CategoryId,
        string? Category, string? SourceName, string? SourceUri, string? LicenseCode,
        string? LicenseUri, long? FileSizeBytes, string? MimeType, int ContentVersion,
        string CreatedAtUtc, string AddedAtUtc, bool HasFile, string Tags);
}
