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

        app.MapGet("/api/maps/status", async (HttpContext context) =>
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

            try
            {
                var info = new FileInfo(archivePath);
                var connectionString = new SqliteConnectionStringBuilder
                {
                    DataSource = archivePath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Cache = SqliteCacheMode.Shared,
                    Pooling = true
                }.ToString();

                await using var connection = new SqliteConnection(connectionString);
                await connection.OpenAsync(context.RequestAborted);

                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT
                        (SELECT value FROM metadata WHERE name = 'name'),
                        (SELECT value FROM metadata WHERE name = 'format'),
                        (SELECT value FROM metadata WHERE name = 'minzoom'),
                        (SELECT value FROM metadata WHERE name = 'maxzoom'),
                        (SELECT value FROM metadata WHERE name = 'bounds'),
                        (SELECT COUNT(*) FROM tiles),
                        (SELECT MIN(zoom_level) FROM tiles),
                        (SELECT MAX(zoom_level) FROM tiles);
                    """;
                await using var reader = await command.ExecuteReaderAsync(context.RequestAborted);
                if (!await reader.ReadAsync(context.RequestAborted))
                    throw new SqliteException("Missing MBTiles metadata.", 1);

                var name = reader.IsDBNull(0) ? null : reader.GetString(0);
                var format = reader.IsDBNull(1) ? null : reader.GetString(1);
                var minZoom = reader.IsDBNull(2) ? (int?)null : int.Parse(reader.GetString(2));
                var maxZoom = reader.IsDBNull(3) ? (int?)null : int.Parse(reader.GetString(3));
                var bounds = reader.IsDBNull(4) ? null : reader.GetString(4);
                var tileCount = reader.GetInt64(5);
                var actualMinZoom = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
                var actualMaxZoom = reader.IsDBNull(7) ? (int?)null : reader.GetInt32(7);

                var valid = format == "pbf" && tileCount > 0 &&
                    minZoom.HasValue && maxZoom.HasValue &&
                    actualMinZoom == minZoom && actualMaxZoom == maxZoom;

                return Results.Ok(new
                {
                    status = valid ? "ready" : "invalid_archive",
                    region = "TR",
                    coverage = "Türkiye · 81 il",
                    format = "MBTiles / Shortbread",
                    archiveAvailable = true,
                    valid,
                    name,
                    tileFormat = format,
                    minZoom,
                    maxZoom,
                    actualMinZoom,
                    actualMaxZoom,
                    tileCount,
                    bounds,
                    sizeBytes = info.Length,
                    lastModifiedUtc = info.LastWriteTimeUtc
                });
            }
            catch (Exception exception) when (exception is SqliteException or FormatException or InvalidOperationException)
            {
                return Results.Ok(new
                {
                    status = "invalid_archive",
                    region = "TR",
                    coverage = "Türkiye · 81 il",
                    format = "MBTiles / Shortbread",
                    archiveAvailable = true,
                    valid = false
                });
            }
        });

        app.MapGet("/api/maps/tiles/{z:int}/{x:int}/{y:int}.pbf", async (
            int z, int x, int y, HttpContext context) =>
        {
            // The installed Geofabrik Shortbread archive currently contains zooms 0–14.
            if (z is < 0 or > 14)
                return Results.BadRequest(new { error = "invalid_zoom", maxZoom = 14 });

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
