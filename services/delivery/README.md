# SENTINEL Delivery Worker

Planned durable message-delivery subsystem.

## Responsibilities
- Claim pending delivery jobs safely.
- Attempt delivery and persist attempt outcomes.
- Retry transient failures with exponential backoff and jitter.
- Use message IDs and idempotency to tolerate duplicate attempts.
- Expose queue depth, oldest pending age, and failure metrics.

## Invariants
- A queued job is durable before the API acknowledges acceptance.
- A process restart must not lose pending jobs.
- Exhausted retries remain visible for operator action; they are not silently discarded.
- Delivery to a recipient is confirmed only after recipient-side durable acceptance.

This folder documents the intended subsystem; executable worker code will follow in a later milestone.
