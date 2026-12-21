using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Sentinel.Api.Health;

namespace Sentinel.Api.Tests;

public sealed class SentinelReadinessTests
{
    [Fact]
    public void Check_IsReady_WhenDashboardFileExists()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var webRoot = Path.Combine(root, "wwwroot");
            Directory.CreateDirectory(webRoot);
            File.WriteAllText(Path.Combine(webRoot, "index.html"), "<html></html>");

            var readiness = new SentinelReadiness(CreateEnvironment(root, webRoot));

            var result = readiness.Check();

            Assert.True(result.IsReady);
            Assert.Equal("ready", result.Checks["configuration"]);
            Assert.Equal("ready", result.Checks["dashboard"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Check_IsNotReady_WhenDashboardFileIsMissing()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var webRoot = Path.Combine(root, "wwwroot");
            Directory.CreateDirectory(webRoot);

            var readiness = new SentinelReadiness(CreateEnvironment(root, webRoot));

            var result = readiness.Check();

            Assert.False(result.IsReady);
            Assert.Equal("unavailable", result.Checks["dashboard"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static IWebHostEnvironment CreateEnvironment(string contentRoot, string webRoot) =>
        new TestWebHostEnvironment
        {
            ApplicationName = "Sentinel.Api.Tests",
            EnvironmentName = Environments.Development,
            ContentRootPath = contentRoot,
            ContentRootFileProvider = new PhysicalFileProvider(contentRoot),
            WebRootPath = webRoot,
            WebRootFileProvider = new PhysicalFileProvider(webRoot)
        };

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Sentinel.Api.Tests";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = string.Empty;
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
