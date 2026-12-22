# SENTINEL Roadmap

This roadmap is a proposed sequence, not a promise of dates. One application codebase must serve the phone, Linux, Windows, and Docker deployment targets. Do not create parallel implementations.

## Phase 0 — LG V20 compatibility proof (first)
- [ ] Confirm exact LG V20 model, Android version, ABI, free storage, and available RAM.
- [ ] Install Termux and Debian ARM64 using PRoot-Distro.
- [ ] Test Linux ARM64 ASP.NET Core runtime compatibility inside PRoot.
- [ ] Run a minimal HTTP health endpoint and reach it from another LAN device.
- [ ] Test screen-off/background survival, Wi-Fi behavior, restart recovery, thermals, and battery drain.
- [ ] Record a go/no-go decision before building the full server.

**Exit criteria:** a repeatable documented procedure starts the same server binary on the LG V20 and makes it reachable over the local network.

## Phase 1 — Single-node vertical slice
- [ ] Create the .NET solution and ASP.NET Core API, if Phase 0 validates the runtime.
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

## Phase 3 — Portable deployment
- [ ] Add a Linux ARM64/x64 service deployment path.
- [ ] Add a Windows service/host deployment path.
- [ ] Add a Dockerfile and Compose deployment using the same application artifacts.
- [ ] Test the same database migrations and API behavior on every supported host.
- [ ] Document configuration, persistent volumes, backup, upgrade, and rollback.

**Exit criteria:** no forked backend; the same application version passes the same integration tests on each deployment target.

## Phase 4 — Incident coordination
- [ ] Add incidents, membership, and role-based permissions.
- [ ] Add operator dashboard and audit events.
- [ ] Add backup, restore, and retention workflows.

## Phase 5 — Deferred: node-to-node delivery

Multi-node federation, hotspot chaining, phone-to-phone relaying, and mesh routing are outside the current product scope. Reconsider this phase only if a supported, permission-compliant relay path is available on the target iOS/Android devices and passes real-device testing..

## Phase 6 — Pilot hardening
- [ ] Threat review and independent security assessment.
- [ ] Load, endurance, power-loss, and recovery tests.
- [ ] Installation guide and operator runbook.
- [ ] Document limitations and supported deployment profiles.

## Release gate

Do not describe SENTINEL as a mesh network, end-to-end encrypted, or production-ready until the relevant capability is implemented, tested, and documented.
