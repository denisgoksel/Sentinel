# SENTINEL Roadmap

This roadmap is a proposed sequence, not a promise of dates. Each phase should finish with a testable acceptance checklist.

## Phase 0 — Foundations (current)
- [x] Establish repository overview and initial architecture.
- [x] Record initial threat model and open questions.
- [ ] Confirm first-release scope and deployment hardware.
- [ ] Select license and contribution policy.

## Phase 1 — Single-node vertical slice
- [ ] Create .NET solution and ASP.NET Core API.
- [ ] Add SQLite persistence and versioned migrations.
- [ ] Implement health/readiness endpoints.
- [ ] Implement authentication, users, and authorization policies.
- [ ] Implement direct text messages with durable acceptance.
- [ ] Add SignalR live updates.
- [ ] Add unit and integration test projects.

**Exit criteria:** two clients on the same LAN can authenticate and exchange text messages while the WAN is disconnected; accepted messages survive a service restart.

## Phase 2 — Offline client experience
- [ ] Build installable PWA shell.
- [ ] Add local outbox and reconnect synchronization.
- [ ] Show queued, accepted, delivered, and failed states accurately.
- [ ] Add accessible connection and sync indicators.

**Exit criteria:** a client can compose while disconnected and safely submit after reconnect without duplicate messages.

## Phase 3 — Incident coordination
- [ ] Add incidents, membership, and role-based permissions.
- [ ] Add operator dashboard and audit events.
- [ ] Add backup, restore, and retention workflows.

## Phase 4 — Resilient node-to-node delivery
- [ ] Define peer protocol and node identity.
- [ ] Implement durable store-and-forward between trusted nodes.
- [ ] Add enrollment, revocation, retry, and replay protection.
- [ ] Test partitions, reconnection, clock skew, and duplicate delivery.

## Phase 5 — Pilot hardening
- [ ] Threat review and independent security assessment.
- [ ] Load, endurance, power-loss, and recovery tests.
- [ ] Installation guide and operator runbook.
- [ ] Document limitations and supported deployment profiles.

## Release gate

Do not describe SENTINEL as a mesh network, end-to-end encrypted, or production-ready until the relevant capability is implemented, tested, and documented.
