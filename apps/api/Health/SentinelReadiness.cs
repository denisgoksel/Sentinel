using Microsoft.AspNetCore.Hosting;

namespace Sentinel.Api.Health;

public sealed class SentinelReadiness(IWebHostEnvironment environment)
{
    public SentinelReadinessResult Check()
    {
        var webRoot = environment.WebRootPath
            ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var dashboardPath = Path.Combine(webRoot, "index.html");
        var dashboardAvailable = File.Exists(dashboardPath);

        return new SentinelReadinessResult(
            IsReady: dashboardAvailable,
            Checks: new Dictionary<string, string>
            {
                ["configuration"] = "ready",
                ["dashboard"] = dashboardAvailable ? "ready" : "unavailable"
            });
    }
}

public sealed record SentinelReadinessResult(
    bool IsReady,
    IReadOnlyDictionary<string, string> Checks);
