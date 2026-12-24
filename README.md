# SENTINEL

**SENTINEL** is an offline-first, disaster-resilient communication platform designed to keep essential local communication and coordination working when internet access or central services are unavailable.

> Initial deployment priority: validate and run a small SENTINEL node on an **LG V20 Android phone**. The same application must remain portable to Linux, Windows, and Docker hosts later.

## Goals

- Keep communication available on a local network without internet access.
- Start with an old Android phone as a low-cost emergency server.
- Preserve one application codebase across Android-hosted Linux userland, Linux, Windows, and containers.
- Let local clients queue messages while temporarily disconnected and synchronize when they reconnect.
- Make deployment practical on modest hardware.
- Protect users with authentication, authorization, encryption in transit, and auditable operations.

## Deployment strategy

- **First target:** LG V20 running Android, using Termux and a Debian ARM64 userland through PRoot-Distro as an experimental hosting path.
- **Important constraint:** Docker Engine is not assumed to run on the unrooted phone. The phone runs the application directly in the Linux userland; Docker images are for later Linux/Windows Docker-capable hosts.
- **Portable runtime:** keep the server application independent of Android-only APIs and publish for Linux ARM64, Linux x64, and Windows as needed.
- **Validation gate:** prove the ASP.NET Core service can run reliably on the actual LG V20 (including background execution, LAN access, storage durability, thermal behavior, and restart recovery) before treating that phone as a supported production host.

## Initial architecture

- **API and realtime gateway:** ASP.NET Core on .NET 10 LTS, with SignalR for live updates, subject to the LG V20 compatibility spike.
- **Persistence:** SQLite for the first single-node deployment; the initial release serves clients connected directly to the LG V20 hotspot.
- **Client:** installable Progressive Web App (PWA), with an explicit offline experience and local outbox.
- **Delivery:** local-first messaging plus a durable queue and retry-based store-and-forward delivery.
- **Deployment:** direct process launch on the phone; Docker Compose and Windows/Linux service installation later, using the same application.

See [Architecture](docs/ARCHITECTURE.md), [Threat Model](docs/THREAT-MODEL.md), and [Roadmap](docs/ROADMAP.md).

## Repository layout

```text
apps/
  api/                 # ASP.NET Core API and realtime gateway
  web/                 # Offline-capable PWA client
services/
  delivery/             # Durable message delivery and retry workers
  discovery/            # Local-network peer discovery (future)
docs/
  adr/                  # Architecture decision records
  ARCHITECTURE.md
  THREAT-MODEL.md
  ROADMAP.md
infra/
  docker/               # Container and Compose deployment assets
  config/               # Example configuration only; never commit secrets
tests/
  unit/
  integration/
```

## Development principles

1. Local operation must not depend on DNS, cloud identity, or a third-party API.
2. A message is not reported as delivered until the receiving node acknowledges durable acceptance.
3. Queued messages must survive process restarts.
4. Network partitions are expected; retries must be bounded and idempotent.
5. Security and privacy are core requirements, not optional add-ons.
6. The system must expose health, queue depth, and delivery state for operators.
7. One codebase and one set of domain/application services; deployment adapters may differ, business logic must not fork.

## Getting started

The repository now contains an executable ASP.NET Core API prototype and deployment scripts for the experimental LG V20 host. The current API exposes:
- `/` — a local status dashboard.
- `/health` — process/application health information.
- `/api/node` — node name, detected local addresses and listening port.
- `/api/devices/register` and `/api/devices/code/{code}` — local eight-digit device directory.
- `/api/messages` — SQLite-backed message submission and inbox retrieval.

The web interface assigns each browser installation a short numeric SENTINEL code, keeps internal UUIDs out of the user experience, supports multiple one-to-one conversations, and shows messages from unknown senders in the inbox. Saved contacts are optional; they do not restrict incoming messages. Group chats are not implemented yet.

The first field deployment runs on an unrooted LG V20 (Android 8) through Termux + Debian ARM64/PRoot-Distro with .NET 10. The API has been built and reached from another device over the local Wi-Fi/hotspot network. This is an experimental single-node service for clients inside the LG V20 hotspot coverage area, **not a mesh network**. Multi-hop relay and hotspot chaining are out of scope. Authentication, authorization, secure transport, rate limiting, peer discovery and end-to-end encryption are not implemented. The current messaging prototype is for controlled local testing only; do not send sensitive information.

For development on a machine with the .NET 10 SDK:

```bash
dotnet build Sentinel.sln -c Release
dotnet run --project apps/api/Sentinel.Api.csproj
```

The current prototype listens on port `8080`. See [LG V20 quickstart](docs/LG-V20-QUICKSTART.md) and [Termux commands](docs/TERMUX-COMMANDS.md) for the experimental phone deployment. Start with the architecture and threat-model documents before implementing protocol or persistence details.

## Local data and offline libraries

Large offline archives and operator data are stored outside Git in the local `data/` directory. For example, keep the Kiwix archive at:

```text
data/
  kiwix/
    wikipedia_tr_all_maxi_2026-09.zim
```

The same relative layout is used on the Mac development checkout and the LG V20 host (`/opt/sentinel/data/kiwix/`). The entire `data/` directory is ignored by Git and must be preserved during deployments and reinstalls. The updater replaces application source, web assets and build output only; it does not replace `data/`.

## Security

Do not commit passwords, private keys, access tokens, real user data, or production configuration. Use `infra/config/sentinel.env.example` as a template. Report suspected vulnerabilities privately to the project maintainers.

## License

No license has been selected yet. Until one is added, all rights are reserved by the repository owner.
