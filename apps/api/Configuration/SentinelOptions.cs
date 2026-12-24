using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Sentinel.Api.Configuration;

public sealed record SentinelOptions(
    string NodeName,
    int HttpPort,
    string DataDirectory,
    string ContentDirectory,
    string EnvironmentName,
    LogLevel LogLevel)
{
    public static SentinelOptions Load(IConfiguration configuration, IHostEnvironment environment)
    {
        var errors = new List<string>();

        var nodeName = configuration["SENTINEL_NODE_NAME"]?.Trim();
        if (string.IsNullOrWhiteSpace(nodeName))
        {
            nodeName = "SENTINEL";
        }
        else if (nodeName.Length > 64 || nodeName.Any(char.IsControl))
        {
            errors.Add("SENTINEL_NODE_NAME must be 1-64 characters and contain no control characters.");
        }

        var portText = configuration["SENTINEL_HTTP_PORT"];
        var port = 8080;
        if (!string.IsNullOrWhiteSpace(portText) &&
            (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
             port is < 1 or > 65535))
        {
            errors.Add("SENTINEL_HTTP_PORT must be an integer between 1 and 65535.");
        }

        var configuredDataDirectory = configuration["SENTINEL_DATA_DIR"];
        if (string.IsNullOrWhiteSpace(configuredDataDirectory))
        {
            configuredDataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SENTINEL");
        }

        string dataDirectory;
        try
        {
            dataDirectory = Path.GetFullPath(configuredDataDirectory, environment.ContentRootPath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            errors.Add("SENTINEL_DATA_DIR must be a valid filesystem path.");
            dataDirectory = Path.Combine(environment.ContentRootPath, "data");
        }

        var configuredContentDirectory = configuration["SENTINEL_CONTENT_DIR"];
        string contentDirectory;
        try
        {
            contentDirectory = string.IsNullOrWhiteSpace(configuredContentDirectory)
                ? Path.Combine(dataDirectory, "content")
                : Path.GetFullPath(configuredContentDirectory, environment.ContentRootPath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            errors.Add("SENTINEL_CONTENT_DIR must be a valid filesystem path.");
            contentDirectory = Path.Combine(dataDirectory, "content");
        }

        var logLevelText = configuration["SENTINEL_LOG_LEVEL"];
        var logLevel = LogLevel.Information;
        if (!string.IsNullOrWhiteSpace(logLevelText) &&
            (!Enum.TryParse(logLevelText, ignoreCase: true, out logLevel) ||
             !Enum.IsDefined(logLevel)))
        {
            errors.Add("SENTINEL_LOG_LEVEL must be one of Trace, Debug, Information, Warning, Error, Critical or None.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Invalid SENTINEL configuration: " + string.Join(" ", errors));
        }

        return new SentinelOptions(
            nodeName,
            port,
            dataDirectory,
            contentDirectory,
            environment.EnvironmentName,
            logLevel);
    }
}
