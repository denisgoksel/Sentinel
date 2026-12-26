using System.Text.Json;

namespace Sentinel.Api.Tests;

public sealed class EmergencyGuidePackageTests
{
    [Fact]
    public void EmergencyGuidePackage_HasUniqueIdsAndCompleteOfflineMetadata()
    {
        var path = FindRepositoryFile("apps/api/wwwroot/data/emergency-guides.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("bundleUpdatedAt", out var updatedAt));
        Assert.False(string.IsNullOrWhiteSpace(updatedAt.GetString()));
        Assert.True(root.TryGetProperty("guides", out var guides));
        Assert.Equal(JsonValueKind.Array, guides.ValueKind);
        Assert.True(guides.GetArrayLength() >= 35);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var guide in guides.EnumerateArray())
        {
            var id = RequiredString(guide, "id");
            Assert.True(ids.Add(id), $"Duplicate emergency guide id: {id}");
            RequiredString(guide, "title");
            RequiredString(guide, "summary");
            RequiredString(guide, "category");
            RequiredString(guide, "sourceName");
            RequiredString(guide, "reviewStatus");

            Assert.True(guide.TryGetProperty("readingMinutes", out var readingMinutes));
            Assert.True(readingMinutes.GetInt32() > 0);
            Assert.True(guide.TryGetProperty("sections", out var sections));
            Assert.Equal(JsonValueKind.Array, sections.ValueKind);
            Assert.NotEmpty(sections.EnumerateArray());

            foreach (var section in sections.EnumerateArray())
            {
                RequiredString(section, "heading");
                var hasBullets = section.TryGetProperty("bullets", out var bullets);
                var hasParagraphs = section.TryGetProperty("paragraphs", out var paragraphs);
                Assert.True(hasBullets || hasParagraphs, $"Section has no content: {id}");
                if (hasBullets)
                {
                    Assert.Equal(JsonValueKind.Array, bullets.ValueKind);
                    foreach (var bullet in bullets.EnumerateArray())
                        Assert.False(string.IsNullOrWhiteSpace(bullet.GetString()));
                }
                if (hasParagraphs)
                {
                    Assert.Equal(JsonValueKind.Array, paragraphs.ValueKind);
                    foreach (var paragraph in paragraphs.EnumerateArray())
                        Assert.False(string.IsNullOrWhiteSpace(paragraph.GetString()));
                }
            }
        }
    }


    [Fact]
    public void EmergencyGuidePage_UsesLegacyAndroidCompatibleSearchCode()
    {
        var path = FindRepositoryFile("apps/api/wwwroot/emergency.html");
        var html = File.ReadAllText(path);

        Assert.DoesNotContain(".flatMap(", html, StringComparison.Ordinal);
        Assert.Contains("function allText(g){var parts=", html, StringComparison.Ordinal);
        Assert.Contains("fetch('/data/emergency-guides.json'", html, StringComparison.Ordinal);
        Assert.Contains("bundleUpdatedAt=data.bundleUpdatedAt", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EmergencyModule_IsLinkedFromDashboardAndShowsSafetyNotice()
    {
        var root = FindRepositoryFile("apps/api/wwwroot/index.html");
        var html = File.ReadAllText(root);
        Assert.Contains("href=\"/emergency.html\"", html, StringComparison.Ordinal);
        Assert.Contains("Acil Durum", html, StringComparison.Ordinal);
        var page = File.ReadAllText(FindRepositoryFile("apps/api/wwwroot/emergency.html"));
        Assert.Contains("112'yi ara", page, StringComparison.Ordinal);
        Assert.Contains("fetch('/data/emergency-guides.json'", page, StringComparison.Ordinal);
        Assert.Contains("reviewStatus", page, StringComparison.Ordinal);
    }

    [Fact]
    public void EmergencyGuidePackage_HasExpectedCoverageAndCategories()
    {
        var path = FindRepositoryFile("apps/api/wwwroot/data/emergency-guides.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var guides = document.RootElement.GetProperty("guides");
        Assert.True(guides.GetArrayLength() >= 38);
        var categories = guides.EnumerateArray().Select(guide => RequiredString(guide, "category")).Distinct(StringComparer.Ordinal).ToArray();
        Assert.True(categories.Length >= 8, "Emergency package should cover multiple distinct emergency categories.");
    }

    private static string RequiredString(JsonElement element, string property)
    {
        Assert.True(element.TryGetProperty(property, out var value), $"Missing property: {property}");
        Assert.Equal(JsonValueKind.String, value.ValueKind);
        var text = value.GetString();
        Assert.False(string.IsNullOrWhiteSpace(text), $"Empty property: {property}");
        return text!;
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
