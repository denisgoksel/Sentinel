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

Peer-to-peer node federation and automatic relay expansion are planned capabilities. The user experience must be server-orchestrated: a nearby node asks the current SENTINEL server to expand the network; the server evaluates the request and coordinates the selected relay node. The relay node's local SENTINEL agent performs only the network operations that its operating system and hardware permit. The first release must not assume that the server can remotely bypass Android permissions or configure another device without a cooperating agent.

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


## 9. Server-orchestrated relay expansion

### User experience

A person near an existing SENTINEL coverage edge chooses "Expand the network" on their connected device. That request is sent to the current SENTINEL server. The user should not need to manually configure IP forwarding, routes, ports, NAT, or relay services.

### Control plane and execution model

1. The requesting node sends an authenticated network-expansion request to the current server.
2. The server checks node identity, authorization, topology, and the requesting node's declared capabilities.
3. The server selects or approves a relay candidate and sends it a scoped relay-activation instruction/configuration.
4. The SENTINEL agent running locally on that relay device performs supported operations through the platform adapter (for example, requesting an OS-supported hotspot/AP mode, starting the relay service, and configuring app-level forwarding).
5. The relay agent reports the actual interfaces, addresses, capabilities, and health state back to the server.
6. The server updates the network topology and advertises the new attachment point to eligible nodes.
7. If activation fails or connectivity is lost, the agent reports failure and the server withdraws the unavailable route.

The server is the control plane: it decides, authorizes, coordinates, and distributes configuration. The relay device is the execution point for local operating-system and network operations. A server cannot remotely open ports, enable hotspot mode, or change Android routing on an uncooperative device merely by sending an HTTP request; a SENTINEL agent, platform permission, and supported hardware are required.

### Relay capability model

Each node advertises capabilities independently:
- client: can connect to another node.
- accessPoint: can create a local Wi-Fi network while maintaining the required upstream link (hardware/OS dependent).
- relay: can forward SENTINEL application traffic between attached nodes and upstream peers.
- ipForwarding: can route IP packets between interfaces (may require privileged OS support).
- storeForward: can persist authorized messages/content and deliver them later.
- cache: can store and serve permitted content.

Do not infer relay or ipForwarding from accessPoint. An AP can exist without usable upstream forwarding. Do not require root for the baseline design: use supported Android APIs and app-level relay where possible, and report unsupported capabilities honestly. Advanced system-level routing may require privileged access or a dedicated router.

### Security and safety

- Relay activation is an authenticated, authorized, auditable operation.
- A node must explicitly consent to being used as a relay and may revoke that consent.
- Commands are scoped, time-limited, replay-protected, and bound to a node identity.
- Private message contents are not exposed to intermediate relays; end-to-end encryption remains a protocol requirement.
- The server must not advertise a relay as active until the agent confirms activation and an end-to-end reachability check succeeds.
- The topology and route state must expire when a relay stops reporting health.

### Important distinction

The user-facing action is one tap, but the underlying operation is distributed: the server orchestrates; each participating node executes locally within its OS/hardware permissions. "Expand network" does not guarantee a specific physical range; actual reach depends on radio conditions, placement, interference, and supported interfaces.


## 10. Offline identity and transport-security sequence

The current message API accepts caller-supplied sender and recipient UUIDs and has no authentication. These values are identifiers only. Treat the current API as development-only.

The accepted design is recorded in [ADR 0002](adr/0002-offline-identity-and-authorization.md). Implementation order is deliberately gated:

1. Provision a node TLS certificate and private key without committing secrets.
2. Provide a documented offline trust/bootstrap experience for iOS and Android clients. A browser certificate warning that users are told to ignore is not an acceptable trust model.
3. Only after HTTPS is verified, add operator-created, high-entropy, single-use enrollment invitations.
4. Create user identities and independently revocable device sessions. Store password hashes and hashes of random opaque session tokens, never plaintext credentials or tokens.
5. Derive message sender identity from the authenticated session. Scope reads to the authenticated user and enforce conversation membership on every operation.
6. Add rate limits, audit events with secret/body redaction, and tests for replay, expiry, revocation and authorization bypass.

Do not expose passwords, invitation codes or bearer tokens over plain HTTP. HTTPS protects transport to the node; it does not provide end-to-end encryption because the node can read message content. E2EE requires a separate protocol and key-management review.
