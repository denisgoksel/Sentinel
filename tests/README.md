# SENTINEL Tests

The initial .NET 10 xUnit test project is `Sentinel.Api.Tests` and is included in the root `Sentinel.sln`.

Run all solution tests from the repository root:

```bash
dotnet test Sentinel.sln -c Release
```

Current coverage:
- `SentinelOptions`: defaults, custom values, invalid HTTP ports, invalid log levels, and relative data-directory resolution.
- `SentinelReadiness`: dashboard present and missing states.

Planned future coverage:
- API endpoint integration tests, including HTTP 503 when readiness requirements are missing.
- Domain rules, authorization policies, and delivery state transitions.
- Database transactions and durable message acceptance.
- Resilience: restarts, disconnected clients, retries, duplicate submissions, and disk-full behavior.

Tests must verify that a message is never reported as durably accepted before its database transaction commits.
