using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sentinel.Api.Configuration;

namespace Sentinel.Api.Tests;

public sealed class SentinelOptionsTests
{
    [Fact]
    public void Load_UsesSafeDefaults_WhenSettingsAreMissing()
    {
        var options = SentinelOptions.Load(
            new ConfigurationBuilder().Build(),
            CreateEnvironment());

        Assert.Equal("SENTINEL", options.NodeName);
        Assert.Equal(8080, options.HttpPort);
        Assert.Equal(LogLevel.Information, options.LogLevel);
        Assert.Equal(Path.Combine(options.DataDirectory, "content"), options.ContentDirectory);
    }

    [Fact]
    public void Load_UsesConfiguredNodePortAndLogLevel()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_NODE_NAME"] = "  TEST-NODE  ",
                ["SENTINEL_HTTP_PORT"] = "8181",
                ["SENTINEL_LOG_LEVEL"] = "Debug",
            })
            .Build();

        var options = SentinelOptions.Load(configuration, CreateEnvironment());

        Assert.Equal("TEST-NODE", options.NodeName);
        Assert.Equal(8181, options.HttpPort);
        Assert.Equal(LogLevel.Debug, options.LogLevel);
    }


    [Fact]
    public void Load_UsesConfiguredContentDirectory()
    {
        var environment = CreateEnvironment();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_DATA_DIR"] = "sentinel-data",
                ["SENTINEL_CONTENT_DIR"] = "content-on-sd"
            })
            .Build();

        var options = SentinelOptions.Load(configuration, environment);

        Assert.Equal(
            Path.GetFullPath("content-on-sd", environment.ContentRootPath),
            options.ContentDirectory);
    }

    [Fact]
    public void Load_DefaultsContentDirectoryUnderDataDirectory()
    {
        var environment = CreateEnvironment();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_DATA_DIR"] = "sentinel-data"
            })
            .Build();

        var options = SentinelOptions.Load(configuration, environment);

        Assert.Equal(
            Path.Combine(Path.GetFullPath("sentinel-data", environment.ContentRootPath), "content"),
            options.ContentDirectory);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("not-a-port")]
    public void Load_RejectsInvalidHttpPort(string port)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_HTTP_PORT"] = port
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => SentinelOptions.Load(configuration, CreateEnvironment()));

        Assert.Contains("SENTINEL_HTTP_PORT", exception.Message);
    }

    [Fact]
    public void Load_RejectsUnknownLogLevel()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_LOG_LEVEL"] = "Verbose"
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => SentinelOptions.Load(configuration, CreateEnvironment()));

        Assert.Contains("SENTINEL_LOG_LEVEL", exception.Message);
    }

    [Fact]
    public void Load_ResolvesRelativeDataDirectoryFromContentRoot()
    {
        var environment = CreateEnvironment();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SENTINEL_DATA_DIR"] = "sentinel-data"
            })
            .Build();

        var options = SentinelOptions.Load(configuration, environment);

        Assert.Equal(
            Path.GetFullPath("sentinel-data", environment.ContentRootPath),
            options.DataDirectory);
    }

    private static IHostEnvironment CreateEnvironment() => new TestHostEnvironment
    {
        ApplicationName = "Sentinel.Api.Tests",
        EnvironmentName = Environments.Development,
        ContentRootPath = Path.GetTempPath(),
        ContentRootFileProvider = new NullFileProvider()
    };

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Sentinel.Api.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
