using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

var builder = WebApplication.CreateBuilder(args);

// The LG V20 prototype currently uses one fixed port across the API,
// Termux launcher, health checks and update scripts.
const int port = 8080;
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Keep framework request diagnostics quiet; SENTINEL writes a deliberately
// limited request log below (method, path, status and duration only).
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

var app = builder.Build();
var logger = app.Logger;

app.Use(async (context, next) =>
{
    var started = Stopwatch.GetTimestamp();
    try
    {
        await next();
        var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        // Do not log query strings, headers, bodies, cookies or message content.
        logger.LogInformation(
            "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:F1} ms",
            context.Request.Method,
            context.Request.Path.Value,
            context.Response.StatusCode,
            elapsedMs);
    }
    catch (Exception exception)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        logger.LogError(
            "HTTP {Method} {Path} failed after {ElapsedMs:F1} ms. TraceId={TraceId}; ExceptionType={ExceptionType}",
            context.Request.Method,
            context.Request.Path.Value,
            elapsedMs,
            context.TraceIdentifier,
            exception.GetType().Name);
        throw;
    }
});

app.Lifetime.ApplicationStarted.Register(() =>
    logger.LogInformation("SENTINEL started. Port={Port}; Environment={Environment}", port, app.Environment.EnvironmentName));

app.Lifetime.ApplicationStopping.Register(() =>
    logger.LogInformation("SENTINEL stopping. Port={Port}", port));

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/", () =>
{
    var indexPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "index.html");
    if (!File.Exists(indexPath))
    {
        return Results.Content("<!doctype html><html lang=\"tr\"><meta charset=\"utf-8\"><title>SENTINEL</title><h1>SENTINEL</h1><p>Arayuz dosyasi bulunamadi.</p></html>", "text/html; charset=utf-8");
    }
    return Results.Content(File.ReadAllText(indexPath), "text/html; charset=utf-8");
});

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    application = "SENTINEL",
    version = "0.1.0",
    node = Environment.MachineName,
    port,
    utc = DateTimeOffset.UtcNow
}));

app.MapGet("/api/node", (HttpContext context) =>
{
    // The request host is the address the current client actually used.
    // This is important on Android: hotspot interfaces may be hidden from
    // an unprivileged Termux/PRoot process even though clients can reach them.
    var requestAddress = context.Request.Host.Host;
    var addresses = GetLanAddresses()
        .Prepend(requestAddress)
        .Where(value => IPAddress.TryParse(value, out var parsed) &&
                        !IPAddress.IsLoopback(parsed) &&
                        !parsed.IsIPv6LinkLocal)
        .Distinct()
        .ToArray();

    return Results.Ok(new
    {
        name = "SENTINEL",
        version = "0.1.0",
        addresses,
        requestAddress = IPAddress.TryParse(requestAddress, out var requestedIp) &&
                         !IPAddress.IsLoopback(requestedIp)
            ? requestAddress
            : null,
        port,
        status = "running"
    });
});

app.Run();

static string[] GetLanAddresses()
{
    return NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(a.Address))
        .Select(a => a.Address.ToString())
        .Distinct()
        .ToArray();
}
