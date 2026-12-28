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
        Assert.DoesNotContain("unpkg.com", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tiles.openstreetmap.org", html, StringComparison.OrdinalIgnoreCase);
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
    }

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
