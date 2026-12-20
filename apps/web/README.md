# SENTINEL Web Client

Planned installable Progressive Web App for phones, tablets, and laptops on the local incident network.

## Responsibilities
- Sign-in and secure session handling.
- Conversation and incident views.
- Local outbox for messages composed while disconnected.
- Reconnect synchronization with idempotent submissions.
- Clear queued, accepted, delivered, and failed states.

## Offline requirements
- Cache the application shell and static assets.
- Do not cache sensitive API responses indiscriminately.
- Define local data expiry and sign-out cleanup.
- Treat browser storage as device-local, not as a secure vault.

No client application has been generated yet; this folder currently documents its intended boundary.
