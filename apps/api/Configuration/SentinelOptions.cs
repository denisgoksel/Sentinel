using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Sentinel.Api.Configuration;

public sealed record SentinelOptions(
    string NodeName,
    int HttpPort,
    int HttpsPort,
    string? TlsCertificatePath,
    string? TlsCertificatePassword,
    string DataDirectory,
    string EnvironmentName,
    LogLevel LogLevel)
{
    public bool HttpsEnabled => !string.IsNullOrWhiteSpace(TlsCertificatePath);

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

        var httpsPortText = configuration["SENTINEL_HTTPS_PORT"];
        var httpsPort = 8443;
        if (!string.IsNullOrWhiteSpace(httpsPortText) &&
            (!int.TryParse(httpsPortText, NumberStyles.None, CultureInfo.InvariantCulture, out httpsPort) ||
             httpsPort is < 1 or > 65535))
        {
            errors.Add("SENTINEL_HTTPS_PORT must be an integer between 1 and 65535.");
        }

        var configuredCertificatePath = configuration["SENTINEL_TLS_CERT_PATH"];
        var certificatePassword = configuration["SENTINEL_TLS_CERT_PASSWORD"];
        string? certificatePath = null;
        if (!string.IsNullOrWhiteSpace(configuredCertificatePath))
        {
            try
            {
                certificatePath = Path.GetFullPath(configuredCertificatePath, environment.ContentRootPath);
                if (!File.Exists(certificatePath))
                {
                    errors.Add("SENTINEL_TLS_CERT_PATH does not point to an existing certificate file.");
                }
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                errors.Add("SENTINEL_TLS_CERT_PATH must be a valid filesystem path.");
            }

            if (string.IsNullOrWhiteSpace(certificatePassword))
            {
                errors.Add("SENTINEL_TLS_CERT_PASSWORD is required when HTTPS is enabled.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(certificatePassword))
        {
            errors.Add("SENTINEL_TLS_CERT_PATH is required when SENTINEL_TLS_CERT_PASSWORD is set.");
        }

        if (certificatePath is not null && httpsPort == port)
        {
            errors.Add("SENTINEL_HTTPS_PORT must differ from SENTINEL_HTTP_PORT when HTTPS is enabled.");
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
            httpsPort,
            certificatePath,
            certificatePassword,
            dataDirectory,
            environment.EnvironmentName,
            logLevel);
    }
}
