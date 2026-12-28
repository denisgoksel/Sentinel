namespace Sentinel.Api.Maps;

/// <summary>
/// Locates the separately stored map archive without changing SENTINEL's existing
/// LocalApplicationData database/content location.
/// </summary>
public static class OfflineMapPathResolver
{
    public static string Resolve(
        string? configuredMapsDirectory,
        string contentRootPath,
        string dataDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configuredMapsDirectory))
            return Path.GetFullPath(configuredMapsDirectory, contentRootPath);

        var defaultDirectory = Path.Combine(dataDirectory, "maps");
        if (File.Exists(Path.Combine(defaultDirectory, "turkey.mbtiles")))
            return defaultDirectory;

        // Development checkout: data/maps lives at the repository root, while
        // ASP.NET's content root may be apps/api. LG V20 publish root is /opt/sentinel.
        for (var directory = new DirectoryInfo(contentRootPath);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "data", "maps");
            if (File.Exists(Path.Combine(candidate, "turkey.mbtiles")))
                return candidate;
        }

        return defaultDirectory;
    }
}
