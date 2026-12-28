using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Sentinel.Api.Messaging;
using Sentinel.Api.ContentCatalog;
using Sentinel.Api.Persistence;
using Sentinel.Api.Configuration;
using Sentinel.Api.Health;
using Sentinel.Api.Maps;

var builder = WebApplication.CreateBuilder(args);

// Centralized, validated settings. Defaults preserve the current LG V20 setup.
var options = SentinelOptions.Load(builder.Configuration, builder.Environment);
builder.Logging.SetMinimumLevel(options.LogLevel);
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.MaxRequestBodySize = 32 * 1024;
    serverOptions.ListenAnyIP(options.HttpPort);
});

// Keep framework request diagnostics quiet; SENTINEL writes a deliberately
// limited request log below (method, path, status and duration only).
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

builder.Services.AddSingleton<SentinelReadiness>();
builder.Services.AddSingleton(new SqliteMessageStore(options.DataDirectory));
builder.Services.AddSingleton(new SqliteContentCatalogStore(options.DataDirectory));
builder.Services.AddSingleton(new SentinelStorageHealth(options.DataDirectory, options.ContentDirectory));
builder.Services.AddSingleton<IContentFileStorage>(_ => new FileSystemContentStorage(options.ContentDirectory));
builder.Services.AddSingleton(new EmergencyGuideCatalog(options.DataDirectory));

var app = builder.Build();
ContentFileEndpoints.Map(app, options.DataDirectory);
var mapsDirectory = OfflineMapPathResolver.Resolve(
    builder.Configuration["SENTINEL_MAPS_DIR"], app.Environment.ContentRootPath, options.DataDirectory);
OfflineMapEndpoints.Map(app, mapsDirectory);
ContentCatalogEndpoints.Map(app, options.DataDirectory);
var messageStore = app.Services.GetRequiredService<SqliteMessageStore>();
var contentCatalogStore = app.Services.GetRequiredService<SqliteContentCatalogStore>();
await messageStore.InitializeAsync();
await contentCatalogStore.InitializeAsync();
await ContentLibrarySeeder.SeedAsync(options.DataDirectory,
    app.Services.GetRequiredService<IContentFileStorage>(), app.Environment.WebRootPath);
var logger = app.Logger;

// Kiwix adapter: keep the ZIM server private to the node and expose only
// bounded search/article reads through the SENTINEL origin.
var kiwixHttp = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:8081/"), Timeout = TimeSpan.FromSeconds(30) };
app.MapGet("/api/wiki/search", async (string? q, int? start, HttpContext context) =>
{
    if (string.IsNullOrWhiteSpace(q) || q.Length > 120 || q.Any(char.IsControl))
        return Results.BadRequest(new { error = "invalid_query" });
    var offset = Math.Clamp(start ?? 0, 0, 10000);
    try
    {
        using var response = await kiwixHttp.GetAsync(
            "search?content=wikipedia_tr_all_maxi_2026-09&pattern=" + Uri.EscapeDataString(q) +
            "&format=xml&pageLength=25&start=" + offset, context.RequestAborted);
        var body = await response.Content.ReadAsStringAsync(context.RequestAborted);
        return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/xml",
            Encoding.UTF8, (int)response.StatusCode);
    }
    catch (HttpRequestException)
    {
        return Results.Problem(title: "Kiwix is not running.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Problem(title: "Wikipedia search timed out.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
});
app.MapGet("/api/wiki/resource", async (string? path, HttpContext context) =>
{
    if (string.IsNullOrWhiteSpace(path) || path.Length > 2048 ||
        path.StartsWith('/') || path.Contains("..", StringComparison.Ordinal) ||
        path.Any(char.IsControl) || Uri.TryCreate(path, UriKind.Absolute, out _))
        return Results.BadRequest(new { error = "invalid_resource_path" });
    try
    {
        var upstreamPath = "raw/wikipedia_tr_all_maxi_2026-09/content/" +
            string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
        using var response = await kiwixHttp.GetAsync(upstreamPath, context.RequestAborted);
        if (!response.IsSuccessStatusCode)
            return Results.StatusCode((int)response.StatusCode);
        if (response.Content.Headers.ContentLength is > 20_971_520)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        var bytes = await response.Content.ReadAsByteArrayAsync(context.RequestAborted);
        if (bytes.Length > 20_971_520)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
        return Results.Bytes(bytes, contentType);
    }
    catch (HttpRequestException)
    {
        return Results.Problem(title: "Kiwix is not running.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Problem(title: "Wikipedia resource request timed out.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
});
app.MapGet("/api/wiki/article", async (string? path, HttpContext context) =>
{
    if (string.IsNullOrWhiteSpace(path) || path.Length > 1024 ||
        path.StartsWith('/') || path.Contains("..", StringComparison.Ordinal) ||
        path.Any(char.IsControl) || Uri.TryCreate(path, UriKind.Absolute, out _))
        return Results.BadRequest(new { error = "invalid_article_path" });
    try
    {
        using var response = await kiwixHttp.GetAsync(
            "raw/wikipedia_tr_all_maxi_2026-09/content/" + string.Join("/", path.Split('/').Select(Uri.EscapeDataString)),
            context.RequestAborted);
        var body = await response.Content.ReadAsStringAsync(context.RequestAborted);
        return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8",
            Encoding.UTF8, (int)response.StatusCode);
    }
    catch (HttpRequestException)
    {
        return Results.Problem(title: "Kiwix is not running.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Problem(title: "Wikipedia article request timed out.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
});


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
    logger.LogInformation("SENTINEL started. Node={NodeName}; HttpPort={HttpPort}; Environment={Environment}; DataDirectory={DataDirectory}", options.NodeName, options.HttpPort, options.EnvironmentName, options.DataDirectory));

app.Lifetime.ApplicationStopping.Register(() =>
    logger.LogInformation("SENTINEL stopping. Node={NodeName}; Port={Port}", options.NodeName, options.HttpPort));

app.UseDefaultFiles();
var staticFileContentTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
staticFileContentTypes.Mappings[".pbf"] = "application/x-protobuf";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = staticFileContentTypes
});

app.MapGet("/", () =>
{
    var indexPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "index.html");
    if (!File.Exists(indexPath))
    {
        return Results.Content("<!doctype html><html lang=\"tr\"><meta charset=\"utf-8\"><title>SENTINEL</title><h1>SENTINEL</h1><p>Arayuz dosyasi bulunamadi.</p></html>", "text/html; charset=utf-8");
    }
    return Results.Content(File.ReadAllText(indexPath), "text/html; charset=utf-8");
});

// Public emergency guide reads are limited to reviewed, explicitly published items.
app.MapGet("/api/emergency/guides", async (
    string? q,
    int? limit,
    EmergencyGuideCatalog guides,
    HttpContext context) =>
{
    if (q?.Length > 120 || q?.Any(char.IsControl) == true)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["q"] = ["q must be at most 120 printable characters."]
        });

    if (limit is < 1 or > 50)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["limit"] = ["limit must be between 1 and 50."]
        });

    try
    {
        var items = await guides.SearchAsync(q, limit ?? 20, context.RequestAborted);
        return Results.Ok(new { items, count = items.Count });
    }
    catch (SqliteException exception)
    {
        logger.LogError("Emergency guide catalog query failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier, exception.SqliteErrorCode);
        return Results.Problem(title: "Emergency guide catalog is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/emergency/guides/categories", async (
    EmergencyGuideCatalog guides,
    HttpContext context) =>
{
    try
    {
        return Results.Ok(await guides.GetCategoriesAsync(context.RequestAborted));
    }
    catch (SqliteException exception)
    {
        logger.LogError("Emergency guide categories query failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier, exception.SqliteErrorCode);
        return Results.Problem(title: "Emergency guide catalog is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/emergency/guides/{id}", async (
    string id,
    EmergencyGuideCatalog guides,
    HttpContext context) =>
{
    if (!Guid.TryParse(id, out var guideId) || guideId == Guid.Empty)
        return Results.BadRequest(new { error = "invalid_guide_id" });

    try
    {
        var item = await guides.GetAsync(guideId, context.RequestAborted);
        return item is null ? Results.NotFound(new { error = "guide_not_found" }) : Results.Ok(item);
    }
    catch (SqliteException exception)
    {
        logger.LogError("Emergency guide detail query failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier, exception.SqliteErrorCode);
        return Results.Problem(title: "Emergency guide catalog is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/health", (HttpContext context) => Results.Ok(new
{
    status = "ok",
    application = "SENTINEL",
    version = "0.1.0",
    node = options.NodeName,
    scheme = "http",
        port = options.HttpPort,
    utc = DateTimeOffset.UtcNow
}));

// Read-only storage and content-catalog diagnostics. Filesystem paths are not exposed.
app.MapGet("/health/storage", async (SentinelStorageHealth storageHealth, HttpContext context) =>
{
    var snapshot = await storageHealth.GetSnapshotAsync(context.RequestAborted);
    return Results.Ok(snapshot);
});

 // Liveness only answers whether the process can serve an HTTP request.
app.MapGet("/health/live", () => Results.Ok(new
{
    status = "alive",
    application = "SENTINEL",
    utc = DateTimeOffset.UtcNow
}));

// Readiness checks the runtime assets required for the current dashboard/API prototype.
app.MapGet("/health/ready", (SentinelReadiness readiness) =>
{
    var result = readiness.Check();
    var payload = new
    {
        status = result.IsReady ? "ready" : "not_ready",
        application = "SENTINEL",
        node = options.NodeName,
        port = options.HttpPort,
        checks = result.Checks,
        utc = DateTimeOffset.UtcNow
    };

    return result.IsReady
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
});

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
        name = options.NodeName,
        version = "0.1.0",
        addresses,
        requestAddress = IPAddress.TryParse(requestAddress, out var requestedIp) &&
                         !IPAddress.IsLoopback(requestedIp)
            ? requestAddress
            : null,
        scheme = "http",
        port = options.HttpPort,
        status = "running"
    });
});


// Device registration gives each browser installation a short, human-friendly
// numeric code. The code is an address, NOT a password or proof of identity.
app.MapPost("/api/devices/register", async (RegisterDeviceRequest request, HttpContext context) =>
{
    if (request.DeviceId == Guid.Empty ||
        (request.DisplayName?.Length > 32) ||
        request.DisplayName?.Any(char.IsControl) == true)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["device"] = ["A valid device UUID and a display name of at most 32 printable characters are required."]
        });
    }

    try
    {
        var device = await messageStore.RegisterDeviceAsync(request, context.RequestAborted);
        return Results.Ok(device);
    }
    catch (SqliteException exception)
    {
        logger.LogError("Device registration failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier, exception.SqliteErrorCode);
        return Results.Problem(title: "Device registration is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/devices/code/{code}", async (string code, HttpContext context) =>
{
    if (code.Length != 8 || code.Any(character => !char.IsAsciiDigit(character)))
        return Results.BadRequest(new { error = "invalid_device_code" });

    try
    {
        var device = await messageStore.GetDeviceByCodeAsync(code, context.RequestAborted);
        return device is null ? Results.NotFound(new { error = "device_not_found" }) : Results.Ok(device);
    }
    catch (SqliteException exception)
    {
        logger.LogError("Device lookup failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier, exception.SqliteErrorCode);
        return Results.Problem(title: "Device lookup is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

 // Messaging endpoints are a controlled-development prototype. SenderId and
 // RecipientId are identifiers only; authentication/authorization are not implemented.
app.MapPost("/api/messages", async (SubmitMessageRequest request, HttpContext context) =>
{
    if (request.Id == Guid.Empty ||
        request.ConversationId == Guid.Empty ||
        request.SenderId == Guid.Empty ||
        request.RecipientId == Guid.Empty ||
        string.IsNullOrWhiteSpace(request.Body) ||
        CountUnicodeScalars(request.Body) > 4000)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["request"] = ["All IDs must be non-empty UUIDs and body must contain 1-4000 characters."]
        });
    }

    try
    {
        var result = await messageStore.SaveAsync(request, context.RequestAborted);
        var response = new
        {
            id = result.Message.Id,
            status = result.Message.Status,
            createdAtUtc = result.Message.CreatedAtUtc,
            acceptedAtUtc = result.Message.AcceptedAtUtc
        };

        return result.WasCreated
            ? Results.Json(response, statusCode: StatusCodes.Status201Created)
            : Results.Ok(response);
    }
    catch (MessageIdConflictException)
    {
        return Results.Conflict(new { error = "message_id_conflict" });
    }
    catch (SqliteException exception)
    {
        logger.LogError(
            "Message persistence failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier,
            exception.SqliteErrorCode);
        return Results.Problem(
            title: "Message storage is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/messages", async (
    string? recipientId,
    string? after,
    int? limit,
    HttpContext context) =>
{
    if (!Guid.TryParse(recipientId, out var parsedRecipient) || parsedRecipient == Guid.Empty)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["recipientId"] = ["A non-empty recipientId UUID is required."]
        });
    }

    DateTimeOffset? parsedAfter = null;
    if (!string.IsNullOrWhiteSpace(after))
    {
        if (!DateTimeOffset.TryParse(
                after,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var timestamp))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["after"] = ["after must be a valid ISO-8601 timestamp."]
            });
        }

        parsedAfter = timestamp;
    }

    var pageSize = limit ?? 50;
    if (pageSize is < 1 or > 100)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["limit"] = ["limit must be between 1 and 100."]
        });
    }

    try
    {
        var messages = await messageStore.GetForRecipientAsync(
            parsedRecipient,
            parsedAfter,
            pageSize,
            context.RequestAborted);
        return Results.Ok(messages);
    }
    catch (SqliteException exception)
    {
        logger.LogError(
            "Message query failed. TraceId={TraceId}; SqliteErrorCode={SqliteErrorCode}",
            context.TraceIdentifier,
            exception.SqliteErrorCode);
        return Results.Problem(
            title: "Message storage is temporarily unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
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

static int CountUnicodeScalars(string value)
{
    var count = 0;
    foreach (var rune in value.EnumerateRunes())
    {
        count++;
        if (count > 4000)
        {
            return count;
        }
    }

    return count;
}
