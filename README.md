# SENTINEL

**SENTINEL** is an offline-first, disaster-resilient communication platform designed to keep essential local communication and coordination working when internet access or central services are unavailable.

> Project status: early architecture and repository scaffold. The documents describe the initial proposal; implementation decisions may change as requirements are validated.

## Goals

- Keep communication available on a local network without internet access.
- Support store-and-forward delivery when peers or network links are temporarily unavailable.
- Provide resilient local messaging and incident coordination.
- Make deployment practical on modest hardware.
- Protect users with authentication, authorization, encryption in transit, and auditable operations.

## Initial architecture

- **API and realtime gateway:** ASP.NET Core on .NET 10 LTS, with SignalR for live updates.
- **Persistence:** SQLite for the first single-node deployment; storage interfaces keep a path open for a later replicated or multi-node database.
- **Client:** installable Progressive Web App (PWA), with an explicit offline experience and local outbox.
- **Delivery:** local-first messaging plus a durable queue and retry-based store-and-forward delivery.
- **Deployment:** Docker Compose as an optional, reproducible deployment path; the core service should also be runnable directly.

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

## Getting started

The repository currently contains the initial architecture scaffold. Runtime projects and executable deployment files will be added in subsequent milestones. Start with the documents in `docs/` before implementing protocol or persistence details.

## Security

Do not commit passwords, private keys, access tokens, real user data, or production configuration. Use `infra/config/sentinel.env.example` as a template. Report suspected vulnerabilities privately to the project maintainers.

## License

No license has been selected yet. Until one is added, all rights are reserved by the repository owner.
