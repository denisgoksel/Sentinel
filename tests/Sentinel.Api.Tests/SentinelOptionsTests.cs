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
        Assert.Equal(8443, options.HttpsPort);
        Assert.False(options.HttpsEnabled);
        Assert.Equal(LogLevel.Information, options.LogLevel);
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
                ["SENTINEL_HTTPS_PORT"] = "8444"
            })
            .Build();

        var options = SentinelOptions.Load(configuration, CreateEnvironment());

        Assert.Equal("TEST-NODE", options.NodeName);
        Assert.Equal(8181, options.HttpPort);
        Assert.Equal(8444, options.HttpsPort);
        Assert.Equal(LogLevel.Debug, options.LogLevel);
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
