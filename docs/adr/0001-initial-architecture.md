# ADR 0001: One Portable Application, LG V20 First

- Status: Proposed, pending device compatibility proof
- Date: 2026-12-21

## Context

SENTINEL must first be tested as an emergency server on an LG V20 Android phone. Later it may move to a stronger Linux or Windows system and should also support Docker. Maintaining separate phone and server implementations would create unnecessary duplicated work and behavioral drift.

## Decision

- Keep one server codebase and shared domain/application logic.
- First validate an ASP.NET Core Linux ARM64 build inside Debian ARM64 running under Termux PRoot-Distro on the LG V20.
- If the compatibility proof passes, use that same application on the phone and later on Linux/Windows hosts.
- Add Docker packaging for container-capable hosts; do not require Docker Engine on the unrooted Android phone.
- Keep Android-specific setup and lifecycle handling in deployment documentation/scripts, not in business logic.
- Use SQLite for the initial single-node store, with durable storage and backup/restore tests.

## Consequences

### Positive
- One implementation can move from phone to stronger hardware.
- Docker remains a packaging option without constraining the first phone deployment.
- Early device testing exposes resource and lifecycle limits before large implementation effort.

### Trade-offs and risks
- PRoot is not a VM and shares the Android host kernel.
- Android may suspend or kill background processes; a phone may not be reliable as an unattended 24/7 server.
- .NET Linux ARM64 runtime compatibility inside PRoot on the specific LG V20 is not yet proven.
- Docker Engine is not assumed to be available on the phone.
- If the compatibility proof fails, revisit the runtime choice before implementing the product; do not silently start a second backend.

## Revisit when

The LG V20 proof-of-concept has been tested, or target Android version/kernel constraints are confirmed.
