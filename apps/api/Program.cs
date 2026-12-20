using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

var builder = WebApplication.CreateBuilder(args);
var configuredPort = Environment.GetEnvironmentVariable("SENTINEL_PORT");
if (!int.TryParse(configuredPort, out var port) || port is < 1 or > 65535)
{
    port = 8080;
}
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
var app = builder.Build();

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

app.MapGet("/api/node", () => Results.Ok(new
{
    name = "SENTINEL",
    version = "0.1.0",
    addresses = GetLanAddresses(),
    port,
    status = "running"
}));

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
