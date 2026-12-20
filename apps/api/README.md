# SENTINEL API

Planned ASP.NET Core API and SignalR gateway.

## Responsibilities
- Authentication and authorization.
- Conversations, messages, incidents, and membership endpoints.
- Realtime message and delivery-state notifications.
- Health and readiness reporting.

## Implementation rules
- Target .NET 10 LTS unless the supported deployment environment requires a documented change.
- Keep HTTP endpoints thin; put use cases in application services.
- Validate all inputs and authorize every protected operation server-side.
- Persist message and delivery-job records atomically.
- Do not acknowledge durable acceptance before the transaction commits.
- Never log credentials, tokens, or message bodies.

No runtime project has been generated yet; this folder currently documents its intended boundary.
