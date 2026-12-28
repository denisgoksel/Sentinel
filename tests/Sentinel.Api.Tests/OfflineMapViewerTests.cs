using System.Text.Json;

namespace Sentinel.Api.Tests;

public sealed class OfflineMapViewerTests
{
    [Fact]
    public void TurkeyMapStyle_UsesOnlyTheLocalShortbreadTileAndGlyphEndpoints()
    {
        var path = FindRepositoryFile("apps/api/wwwroot/styles/turkey-shortbread.json");
        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var source = root.GetProperty("sources").GetProperty("shortbread");
        Assert.Equal("vector", source.GetProperty("type").GetString());
        Assert.Equal("/api/maps/tiles/{z}/{x}/{y}.pbf",
            source.GetProperty("tiles")[0].GetString());
        Assert.Equal("/vendor/maps/fonts/{fontstack}/{range}.pbf",
            root.GetProperty("glyphs").GetString());
        Assert.DoesNotContain("https://", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", json, StringComparison.OrdinalIgnoreCase);

        var layers = root.GetProperty("layers").EnumerateArray()
            .Select(layer => layer.GetProperty("id").GetString())
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("ocean", layers);
        Assert.Contains("water-polygons", layers);
        Assert.Contains("land", layers);
        Assert.Contains("streets", layers);
        Assert.Contains("places", layers);
    }

    [Fact]
    public void TurkeyMapPage_UsesLocalRendererAndSameOriginApi()
    {
        var html = File.ReadAllText(FindRepositoryFile("apps/api/wwwroot/maps.html"));

        Assert.Contains("/vendor/maps/maplibre-gl.js", html, StringComparison.Ordinal);
        Assert.Contains("/vendor/maps/maplibre-gl.css", html, StringComparison.Ordinal);
        Assert.Contains("/styles/turkey-shortbread.json", html, StringComparison.Ordinal);
        Assert.Contains("/api/maps/status", html, StringComparison.Ordinal);
        Assert.Contains("new URL(path,window.location.href).href", html, StringComparison.Ordinal);
        Assert.Contains(".replace(/%7B/gi,'{').replace(/%7D/gi,'}')", html, StringComparison.Ordinal);
        Assert.Contains("source.tiles=source.tiles.map(sameOriginUrl)", html, StringComparison.Ordinal);
        Assert.Contains("mapStyle.glyphs=sameOriginUrl(mapStyle.glyphs)", html, StringComparison.Ordinal);
        Assert.Contains("style:mapStyle", html, StringComparison.Ordinal);
        Assert.Contains("const turkeyBounds=[[25.52398,35.717],[44.85992,43.07481]]", html, StringComparison.Ordinal);
        Assert.Contains("map.fitBounds(turkeyBounds", html, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(html, "map.fitBounds("));
        Assert.Contains("maxZoom:6", html, StringComparison.Ordinal);
        Assert.Contains("console.error('[SENTINEL MAP]'", html, StringComparison.Ordinal);
        Assert.Contains("Harita yükleme hatası", html, StringComparison.Ordinal);
        Assert.Contains("20 saniyede yüklenemedi", html, StringComparison.Ordinal);
        Assert.Contains("map.on('idle'", html, StringComparison.Ordinal);
        Assert.DoesNotContain("unpkg.com", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tiles.openstreetmap.org", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApiServesPbfGlyphFilesThroughStaticFilesMiddleware()
    {
        var program = File.ReadAllText(FindRepositoryFile("apps/api/Program.cs"));
        Assert.Contains("staticFileContentTypes.Mappings[\".pbf\"] = \"application/x-protobuf\"",
            program, StringComparison.Ordinal);
        Assert.Contains("ContentTypeProvider = staticFileContentTypes", program, StringComparison.Ordinal);
    }

    [Fact]
    public void MapAssetInstaller_PinsRendererAndInstallsTurkishGlyphCoverage()
    {
        var script = File.ReadAllText(FindRepositoryFile("scripts/install-map-assets.sh"));

        Assert.Contains("VERSION=\"5.6.2\"", script, StringComparison.Ordinal);
        Assert.Contains("0-255", script, StringComparison.Ordinal);
        Assert.Contains("256-511", script, StringComparison.Ordinal);
        Assert.Contains("Open%20Sans%20Semibold", script, StringComparison.Ordinal);
        Assert.Contains("maplibre-gl.js", script, StringComparison.Ordinal);
        Assert.Contains("maplibre-gl.css", script, StringComparison.Ordinal);
        Assert.Contains(": > \"$FONT_DIR/1536-1791.pbf\"", script, StringComparison.Ordinal);
        Assert.Contains(": > \"$FONT_DIR/4096-4351.pbf\"", script, StringComparison.Ordinal);
    }

    [Fact]
    public void MapPathResolver_FindsRepositoryDataFolderWithoutMovingApplicationDatabase()
    {
        var temporaryRoot = Path.Combine(Path.GetTempPath(), "sentinel-map-path-" + Guid.NewGuid().ToString("N"));
        var repositoryRoot = Path.Combine(temporaryRoot, "repo");
        var contentRoot = Path.Combine(repositoryRoot, "apps", "api");
        var applicationData = Path.Combine(temporaryRoot, "local-app-data", "SENTINEL");
        var mapsDirectory = Path.Combine(repositoryRoot, "data", "maps");
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(mapsDirectory);
        File.WriteAllText(Path.Combine(mapsDirectory, "turkey.mbtiles"), "test");

        try
        {
            var resolved = Sentinel.Api.Maps.OfflineMapPathResolver.Resolve(null, contentRoot, applicationData);
            Assert.Equal(mapsDirectory, resolved);
            Assert.False(Directory.Exists(Path.Combine(applicationData, "maps")));
        }
        finally
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    [Fact]
    public void MapPathResolver_ExplicitConfigurationTakesPriority()
    {
        var temporaryRoot = Path.Combine(Path.GetTempPath(), "sentinel-map-config-" + Guid.NewGuid().ToString("N"));
        var contentRoot = Path.Combine(temporaryRoot, "apps", "api");
        var configured = Path.Combine(temporaryRoot, "external-map-data");
        Directory.CreateDirectory(contentRoot);

        try
        {
            var resolved = Sentinel.Api.Maps.OfflineMapPathResolver.Resolve(configured, contentRoot, temporaryRoot);
            Assert.Equal(configured, resolved);
        }
        finally
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    private static int CountOccurrences(string value, string token) =>
        value.Split(token, StringSplitOptions.None).Length - 1;

    private static string FindRepositoryFile(string relativePath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException($"Could not locate repository file: {relativePath}");
    }
}
