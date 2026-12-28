using Microsoft.Data.Sqlite;

namespace Sentinel.Api.Maps;

/// <summary>
/// Read-only access to the locally installed Geofabrik Shortbread MBTiles archive.
/// The archive is stored outside the application publish directory.
/// </summary>
public static class OfflineMapEndpoints
{
    public static void Map(WebApplication app, string dataDirectory)
    {
        var archivePath = Path.Combine(dataDirectory, "maps", "turkey.mbtiles");

        app.MapGet("/api/maps/status", () =>
        {
            if (!File.Exists(archivePath))
                return Results.Ok(new
                {
                    status = "not_installed",
                    region = "TR",
                    coverage = "Türkiye · 81 il",
                    format = "MBTiles / Shortbread",
                    archiveAvailable = false
                });

            var info = new FileInfo(archivePath);
            return Results.Ok(new
            {
                status = "archive_present",
                region = "TR",
                coverage = "Türkiye · 81 il",
                format = "MBTiles / Shortbread",
                archiveAvailable = true,
                sizeBytes = info.Length,
                lastModifiedUtc = info.LastWriteTimeUtc
            });
        });

        app.MapGet("/api/maps/tiles/{z:int}/{x:int}/{y:int}.pbf", async (
            int z, int x, int y, HttpContext context) =>
        {
            if (z is < 0 or > 22)
                return Results.BadRequest(new { error = "invalid_zoom" });

            var dimension = 1L << z;
            if (x < 0 || x >= dimension || y < 0 || y >= dimension)
                return Results.BadRequest(new { error = "invalid_tile_coordinate" });

            if (!File.Exists(archivePath))
                return Results.Problem(title: "Türkiye offline map archive is not installed.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);

            var tmsY = dimension - 1 - y;
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = archivePath,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Shared,
                Pooling = true
            }.ToString();

            try
            {
                await using var connection = new SqliteConnection(connectionString);
                await connection.OpenAsync(context.RequestAborted);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT tile_data FROM tiles
                    WHERE zoom_level = $z AND tile_column = $x AND tile_row = $y
                    LIMIT 1;
                    """;
                command.Parameters.AddWithValue("$z", z);
                command.Parameters.AddWithValue("$x", x);
                command.Parameters.AddWithValue("$y", tmsY);
                var value = await command.ExecuteScalarAsync(context.RequestAborted);
                if (value is not byte[] tile || tile.Length == 0)
                    return Results.NotFound();

                context.Response.Headers.CacheControl = "public, max-age=86400";
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["Access-Control-Allow-Origin"] = "*";
                var isGzip = tile.Length >= 2 && tile[0] == 0x1f && tile[1] == 0x8b;
                if (isGzip)
                    context.Response.Headers.ContentEncoding = "gzip";
                return Results.Bytes(tile, "application/vnd.mapbox-vector-tile");
            }
            catch (SqliteException)
            {
                return Results.Problem(title: "Offline map archive could not be read.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
    }
}
