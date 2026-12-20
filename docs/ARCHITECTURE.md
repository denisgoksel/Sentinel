# SENTINEL Architecture (Initial Proposal)

## 1. System shape

SENTINEL starts as a **single-node, local-first system**. A device on the incident network hosts the API, realtime gateway, and durable store. Clients connect over the local network. Internet connectivity is an optional enhancement, never a runtime requirement.

```text
  Phones / laptops
  PWA client (offline cache + outbox)
          |
      Local Wi-Fi / LAN
          |
  SENTINEL node
  +-------------------------------+
  | ASP.NET Core API              |
  | SignalR realtime gateway      |
  | Authentication / authorization|
  | Message and incident services |
  | Durable delivery worker       |
  +-------------------------------+
          |
       SQLite
```

Peer-to-peer node federation and automatic mesh routing are future capabilities, not assumptions of the first release.

## 2. Main components

### API and realtime gateway
- ASP.NET Core on .NET 10 LTS.
- HTTP endpoints for identity, conversations, messages, incidents, and node health.
- SignalR for low-latency updates on the local network.
- Explicit API versioning and request validation.

### Web client
- Installable Progressive Web App.
- App shell and static assets cached for offline launch.
- Local outbox records messages created while disconnected.
- Clear states: queued locally, accepted by server, delivered to recipient, failed.
- Sensitive message content must not be placed in an unprotected browser cache.

### Persistence
- SQLite for the first single-node installation.
- Repository interfaces isolate persistence from application logic.
- Durable message records and delivery attempts survive restarts.
- Schema migrations are versioned and tested.

### Delivery worker
- Reads pending deliveries from durable storage.
- Retries transient failures with exponential backoff and jitter.
- Uses stable message IDs and idempotency keys to prevent duplicate processing.
- Records attempts and final delivery state.
- Never silently drops a message after retry exhaustion.

### Local discovery (later milestone)
- Discovery must work without public DNS or internet access.
- Candidate mechanisms include mDNS and an operator-configured node address.
- Discovery is not authentication: every peer must still establish trust.

## 3. Core message lifecycle

1. Client creates a message with a globally unique ID and stores it in its local outbox.
2. Client submits it to the local SENTINEL node.
3. Server validates identity, authorization, size limits, and destination.
4. Server commits the message and its delivery job in one database transaction.
5. Server acknowledges **accepted** only after the durable commit succeeds.
6. Delivery worker attempts delivery and records each outcome.
7. Recipient acknowledges durable acceptance; sender can then see **delivered**.
8. If the network is unavailable, the job remains queued for later retry.

"Accepted" and "delivered" are distinct states and must never be conflated.

## 4. Initial domain concepts

- **User:** an authenticated person or operator account.
- **Node:** a SENTINEL installation with a stable node identifier.
- **Conversation:** a direct or group communication channel.
- **Message:** immutable content and metadata with a unique ID.
- **Delivery:** per-recipient delivery state and attempt history.
- **Incident:** an operational event used to organize coordination.
- **Membership:** the authorization relationship between users and conversations/incidents.

## 5. Security boundaries

- Local network access is not proof of identity or authorization.
- Require authenticated sessions and server-side authorization checks.
- Use HTTPS where certificates can be provisioned; document the local trust/bootstrap process.
- Encrypt secrets at rest and keep keys outside source control.
- Apply message size limits, rate limits, and audit security-sensitive actions.
- Minimize personal data and define retention/deletion behavior before production use.

## 6. Operational requirements

- Health endpoint reports process and persistence readiness.
- Operator view exposes connected clients, queued deliveries, retry failures, and disk usage.
- Logs are structured and must not contain message bodies, passwords, tokens, or private keys.
- Backups must be tested with restore drills.
- The system must continue local operation when WAN connectivity is absent.

## 7. Quality attributes and constraints

| Attribute | Initial requirement |
|---|---|
| Offline operation | Core messaging works on LAN without internet |
| Durability | Accepted messages survive service restart |
| Delivery semantics | At-least-once attempts with idempotent processing |
| Deployment | One-node setup on modest hardware |
| Observability | Health, queue depth, and delivery outcomes |
| Security | Authentication, authorization, transport protection, audit trail |
| Recovery | Documented backup and restore procedure |

## 8. Open design questions

- Expected users and concurrent clients per node?
- Must multiple SENTINEL nodes exchange messages in the first release?
- Is end-to-end encryption required from the first public pilot?
- Which identity bootstrap model is acceptable during a total internet outage?
- What hardware and operating systems must be supported?
- What message types are in scope: text only, attachments, voice, location, or alerts?

These questions must be answered before locking the wire protocol or claiming mesh-network capability.
