# ADR 0001: Initial SENTINEL Architecture

- Status: Proposed
- Date: 2026-12-21

## Context

SENTINEL is intended to preserve essential communication when internet access or central services are unavailable. The first implementation needs a small operational footprint and a testable path to later resilience features.

## Decision

Start with a single-node, local-first architecture:
- ASP.NET Core on .NET 10 LTS for the API and realtime gateway.
- SignalR for live client updates.
- SQLite for the initial single-node durable store.
- An installable PWA for clients, with a local outbox.
- A durable delivery worker using retry and idempotency.
- Docker Compose as an optional deployment mechanism.

Keep persistence, delivery, and transport behind interfaces so later multi-node delivery can be introduced without pretending it already exists.

## Consequences

### Positive
- A single node can be deployed and tested on modest hardware.
- The first vertical slice is achievable without solving distributed consensus.
- WAN independence can be validated early.

### Trade-offs
- SQLite is not the final answer for every multi-node topology.
- Browser offline storage requires careful privacy and retention design.
- SignalR provides realtime transport, not durable delivery by itself.
- Node federation, mesh routing, and end-to-end encryption remain explicit future work until designed and tested.

## Revisit when

Requirements confirm multiple active nodes, expected scale, client platforms, and the required cryptographic model.
