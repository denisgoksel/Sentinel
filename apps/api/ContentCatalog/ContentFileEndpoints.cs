using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http.Headers;
using Microsoft.Data.Sqlite;
using Microsoft.Net.Http.Headers;

namespace Sentinel.Api.ContentCatalog;

/// <summary>
/// Read-only delivery of explicitly published catalog files.
/// No client-controlled paths or storage keys are accepted.
/// </summary>
public static class ContentFileEndpoints
{
    public static void Map(WebApplication app, string dataDirectory)
    {
        app.MapGet("/api/content/{id:guid}/file", async (
            Guid id,
            IContentFileStorage storage,
            HttpContext context) =>
        {
            if (id == Guid.Empty)
                return Results.BadRequest(new { error = "invalid_content_id" });

            try
            {
                var metadata = await FindPublishedFileAsync(dataDirectory, id, context.RequestAborted);
                if (metadata is null)
                    return Results.NotFound(new { error = "content_not_found" });

                if (string.IsNullOrWhiteSpace(metadata.StorageKey))
                    return Results.Conflict(new { error = "content_has_no_file" });

                if (!IsSha256(metadata.Sha256))
                    return Results.Problem(
                        title: "Content file metadata is incomplete.",
                        statusCode: StatusCodes.Status503ServiceUnavailable);

                Stream stream;
                try
                {
                    stream = await storage.OpenReadAsync(metadata.StorageKey, context.RequestAborted);
                }
                catch (FileNotFoundException)
                {
                    return Results.NotFound(new { error = "content_file_not_found" });
                }
                catch (DirectoryNotFoundException)
                {
                    return Results.Problem(
                        title: "Content storage is unavailable.",
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
                catch (ContentStorageUnavailableException)
                {
                    return Results.Problem(
                        title: "Content storage is unavailable.",
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }

                var contentType = IsSafeMimeType(metadata.MimeType)
                    ? metadata.MimeType!
                    : "application/octet-stream";
                var etag = new EntityTagHeaderValue("\"" + metadata.Sha256!.ToLowerInvariant() + "\"");
                context.Response.Headers.ContentDisposition =
                    new ContentDispositionHeaderValue("inline")
                    {
                        FileNameStar = SanitizeFileName(metadata.Title)
                    }.ToString();
                context.Response.Headers.XContentTypeOptions = "nosniff";

                return Results.File(
                    stream,
                    contentType,
                    enableRangeProcessing: true,
                    entityTag: etag);
            }
            catch (SqliteException exception)
            {
                context.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("SENTINEL.ContentFiles")
                    .LogError("Content file metadata query failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
                        context.TraceIdentifier, exception.SqliteErrorCode);
                return Results.Problem(
                    title: "Content catalog is temporarily unavailable.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
    }

    private static async Task<ContentFileMetadata?> FindPublishedFileAsync(
        string dataDirectory,
        Guid id,
        CancellationToken cancellationToken)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "sentinel.db"),
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        }.ToString();

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Title, StorageKey, MimeType, Sha256
            FROM ContentItems
            WHERE Id = $id
              AND PublicationStatus = 'published'
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new ContentFileMetadata(
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3));
    }

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static bool IsSafeMimeType(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        MediaTypeHeaderValue.TryParse(value, out var parsed) &&
        parsed.Parameters.Count == 0 &&
        !value.Any(char.IsControl);

    private static string SanitizeFileName(string title)
    {
        var safe = new string(title
            .Select(character => char.IsControl(character) || character is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|'
                ? '_'
                : character)
            .ToArray())
            .Trim()
            .Trim('.');
        if (string.IsNullOrWhiteSpace(safe))
            safe = "sentinel-content";
        return safe.Length > 120 ? safe[..120] : safe;
    }

    private sealed record ContentFileMetadata(
        string Title,
        string? StorageKey,
        string? MimeType,
        string? Sha256);
}
