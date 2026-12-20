# SENTINEL Architecture

## 1. Deployment-first requirement

The first real hosting target is the **LG V20 Android phone**. SENTINEL must be designed so that the same server application can later run on a conventional Linux server, Windows host, or Docker-capable machine without a second implementation.

The LG V20 path is a feasibility target, not yet a certified deployment. The phone's Android version, kernel, ARM64 userspace compatibility, memory, thermal behavior, storage, battery health, and Android background-process restrictions must be tested on the actual device.

### LG V20 initial hosting approach

1. Install Termux from a trusted supported distribution source.
2. Install PRoot-Distro and create a Debian ARM64 userland.
3. Attempt to run the Linux ARM64 ASP.NET Core application inside that Debian userland.
4. Bind the service only to the intended LAN interface/port and verify access from another device.
5. Keep persistent application data in a clearly documented storage location with backup/export support.
6. Test screen-off/background behavior, Android process killing, reboot recovery, Wi-Fi sleep, and thermal throttling.

PRoot provides a Linux userland; it is not a virtual machine, a separate kernel, or Docker. The Android host kernel and Android power-management policies still apply. Do not assume that a process will remain alive indefinitely in the background.

**Compatibility gate:** .NET/ASP.NET Core running inside PRoot on the LG V20 must be proven by a small runtime spike before the team commits to the full server implementation. If this path fails, reassess the server runtime based on measured device compatibility rather than building two backends.

## 2. One application, multiple deployment targets

Keep domain logic, application services, API contracts, and persistence abstractions in one codebase. Avoid Android-specific business logic and avoid separate phone/server implementations.

| Target | Deployment form | Status |
|---|---|---|
| LG V20 | Termux + Debian ARM64 via PRoot, direct process | First validation target |
| Linux ARM64 / x64 | Native .NET service or Docker | Later target |
| Windows x64 / ARM64 where supported | Native .NET service or Docker Desktop/compatible runtime | Later target |
| Docker | Same application packaged as OCI image; Compose for multi-service deployment | Later target |

Docker is a packaging/deployment option for hosts with a working container engine. Do **not** require Docker Engine on the LG V20. The first phone deployment runs the app directly in its Debian userland. A Dockerfile should be added once the application exists, and should package the same published application rather than introduce a second code path.

## 3. System shape

```text
  Phones / laptops
  PWA client (offline cache + outbox)
          |
      Local Wi-Fi / LAN
          |
  SENTINEL node (first: LG V20)
  +----------------------------------+
  | ASP.NET Core API                 |
  | SignalR realtime gateway         |
  | Authentication / authorization  |
  | Message and incident services    |
  | Durable delivery worker          |
  +----------------------------------+
          |
       SQLite
          |
   Persistent app data
```

Peer-to-peer node federation and automatic mesh routing are future capabilities, not assumptions of the first release.

## 4. Main components

### API and realtime gateway
- Proposed stack: ASP.NET Core on .NET 10 LTS, pending the LG V20 compatibility gate.
- HTTP endpoints for identity, conversations, messages, incidents, and node health.
- SignalR for low-latency updates on the local network.
- Explicit API versioning and request validation.
- No dependence on Android-only APIs in the application layer.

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
- Database files live in durable app storage, not a temporary PRoot directory.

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

## 5. Core message lifecycle

1. Client creates a message with a globally unique ID and stores it in its local outbox.
2. Client submits it to the local SENTINEL node.
3. Server validates identity, authorization, size limits, and destination.
4. Server commits the message and its delivery job in one database transaction.
5. Server acknowledges **accepted** only after the durable commit succeeds.
6. Delivery worker attempts delivery and records each outcome.
7. Recipient acknowledges durable acceptance; sender can then see **delivered**.
8. If the network is unavailable, the job remains queued for later retry.

"Accepted" and "delivered" are distinct states and must never be conflated.

## 6. Security and operational boundaries

- Local network access is not proof of identity or authorization.
- Require authenticated sessions and server-side authorization checks.
- Use HTTPS where certificates can be provisioned; document the local trust/bootstrap process.
- Encrypt secrets at rest and keep keys outside source control.
- Apply message size limits, rate limits, and audit security-sensitive actions.
- Health endpoint reports process and persistence readiness.
- Logs must not contain message bodies, passwords, tokens, or private keys.
- Test backup/restore, process restarts, power loss, disk full, and Android background termination.

## 7. LG V20 feasibility spike (must precede full implementation)

The first technical milestone is a minimal proof, not the complete messaging application:

- Confirm exact Android version and ABI (expected ARM64, verify on device).
- Install Termux and Debian ARM64 PRoot userland.
- Verify the Debian userspace and kernel capabilities.
- Test whether the chosen .NET Linux ARM64 runtime starts in PRoot.
- Run a tiny ASP.NET Core health endpoint.
- Reach it from another device over Wi-Fi/LAN.
- Verify operation with screen off and after a controlled app/process restart.
- Measure idle and light-load memory, CPU, temperature, battery drain, and storage writes.
- Document failures and constraints.

Only after this gate passes should the full API and realtime stack be implemented on the selected runtime.

## 8. Open design questions

- Exact Android version and available RAM/storage on the LG V20?
- Can the service stay alive under the device's power-management settings?
- What is the acceptable battery/thermal profile for emergency use?
- Must multiple SENTINEL nodes exchange messages in the first release?
- Is end-to-end encryption required from the first public pilot?
- What message types are in scope: text only, attachments, voice, location, or alerts?

These questions must be answered before locking the wire protocol or claiming mesh-network capability.
