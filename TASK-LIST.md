# SENTINEL — Task List & Project Handoff Notes

> **Purpose:** This file is the compact, authoritative working memory for future SENTINEL sessions. Read this before reopening source files or asking the user to repeat project history. It records verified work, current device facts, known defects, design constraints, and the next tasks in dependency order.
>
> **Last updated:** 2026-12-26  
> **Repository:** https://github.com/denisgoksel/Sentinel  
> **Default branch:** main  
> **Project name:** SENTINEL (do not revert to the former working name OFFGRID).

---

## 1. Project goal and working rules

SENTINEL is an **offline-first emergency local communication network**. Its first experimental host is an LG V20 Android phone. The long-term goal is to run the same application on the phone, ordinary Linux servers, Windows hosts, and Docker-capable machines.

Core product goal:
- Nearby phones/laptops connect to a common local Wi-Fi/LAN.
- They can reach a SENTINEL node even when the internet/WAN is unavailable.
- Later capabilities: authenticated users, messaging, durable offline queue, store-and-forward, incident coordination, node discovery, and end-to-end encryption.

Important working rules:
1. **Build from simple to complex.** Prove each layer before adding the next.
2. Keep one backend/codebase. Platform-specific differences belong in deployment scripts/adapters, not duplicated business logic.
3. Do not claim a feature works until it has been tested on the target device/network.
4. Do not call the current prototype a mesh network, encrypted messenger, or production-ready system.
5. Prefer small, purposeful repository changes. The user does not want many throwaway diagnostic files or unnecessary documentation.
6. Keep diagnostics in the existing `test-com.sh` unless there is a strong reason otherwise.
7. The user has explicitly authorized changes to this GitHub repository. Make changes directly when asked; report exactly what was changed and what remains unverified.
8. Talk to the user in friendly, direct Turkish; address them casually as “kanka” when natural.

---

## 2. Current verified state

### 2.1 Device and runtime

| Item | Verified value |
|---|---|
| Device | LG V20, model LG-H990 |
| Android | 8.0.0 |
| Android kernel | 3.18.71-perf+ |
| Host shell | Termux |
| Linux userland | Debian ARM64 via PRoot-Distro |
| PRoot guest-reported kernel | 6.17.0-PRoot-Distro |
| PRoot workaround | `PROOT_NO_SECCOMP=1` |
| Python in Debian | 3.13.5 |
| .NET SDK | .NET 10 installed |
| API target framework | `net10.0` |

The phone is unrooted. PRoot is a Linux userland, **not** a virtual machine, a separate kernel, or Docker. Android power management and host-kernel restrictions still apply.

### 2.2 Working server and network

- ASP.NET Core API builds successfully on the phone inside Debian/PRoot.
- Kestrel has been observed listening on `http://0.0.0.0:8080`.
- Binding to the tested ports worked in the Debian/PRoot environment.
- The API health endpoint and node endpoint responded over the local network.
- The user enabled Android's Wi-Fi hotspot manually and connected an iPhone to it.
- The iPhone successfully reached the SENTINEL server without requiring internet access.
- A previous test network exposed the node at `192.168.43.1:8080`.
- The latest dashboard screenshot (2026-12-21) showed the current node at **`192.168.111.3:8080`**. Treat LAN IPs as dynamic; do not hardcode either address.
- The latest screenshot showed the dashboard in Safari with **“SENTINEL çevrimiçi”**, server state **“ÇALIŞIYOR”**, version **0.1.0**, port **8080**, node **SENTINEL**, and a local access URL.
- User confirmed that the latest launcher stop fix worked: **“Ok durdu kanka”**.
- User then showed the live dashboard screenshot. Therefore the web dashboard has now been visually confirmed working at least once, after the earlier missing-file issue.

### 2.3 Current maturity — be precise

**Proven on the LG V20:**
- .NET 10 ASP.NET Core process can build/run in Debian/PRoot.
- HTTP health/API endpoints work.
- Service can bind to port 8080 and be reached from another device on the same Wi-Fi network.
- The HTML dashboard is served and rendered on iPhone Safari.
- The latest `fix-launcher.sh` stop implementation was confirmed by the user to stop the service.

**Not yet proven / not implemented:**
- Android hotspot activation/control by SENTINEL itself. User currently enables hotspot manually.
- Reliable operation with screen off, after long idle periods, or after Android kills background processes.
- Auto-start after phone reboot.
- Stable IP / DHCP reservation / automatic client discovery.
- SQLite-backed message persistence is verified on both MacBook Air M4 and LG V20, including reading a message after an API process restart. SQLite backup/restore is also now verified on the LG V20 using isolated disposable test data; live SENTINEL data was not touched.
- User enrollment/authentication and message authorization are not implemented. The current HTTP message endpoints remain development-only.
- Authenticated client-to-client messaging, attachments and message delivery acknowledgements. The current single-node HTTP storage endpoints are not a secure client experience.
- SignalR/realtime messaging.
- Offline client outbox/PWA installation and synchronization.
- End-to-end encryption or a complete key lifecycle.
- Peer-to-peer federation, store-and-forward between nodes, mesh routing.
- Linux/Windows/Docker deployment verification.
- Production security, load, endurance, thermal, battery and recovery testing.

---

## 3. Repository map and important files

Current known repository structure includes:

- `README.md` — project overview and goals.
- `docs/ARCHITECTURE.md` — intended system architecture and deployment constraints.
- `docs/THREAT-MODEL.md` — initial threat-model notes.
- `docs/ROADMAP.md` — high-level proposed phases.
- `docs/adr/0001-initial-architecture.md` — initial architecture decision record.
- `apps/api/Sentinel.Api.csproj` — ASP.NET Core project; targets .NET 10.
- `apps/api/Program.cs` — current minimal API, static homepage, health and node endpoints.
- `apps/api/wwwroot/index.html` — responsive Turkish dark dashboard.
- `install-termux.sh` — initial Termux + Debian + .NET + app installation.
- `fix-launcher.sh` — latest known corrected Termux launcher installer.
- `update-web.sh` — intended source/build/deploy/restart updater; not yet fully revalidated end-to-end.
- `test-com.sh` — existing diagnostic script; keep reusing this file.
- `docs/LG-V20-QUICKSTART.md` — LG V20 setup notes.
- `infra/config/sentinel.env.example` — example configuration.
- `apps/web/README.md`, `services/delivery/README.md`, `services/discovery/README.md`, `infra/docker/README.md`, `tests/README.md` — placeholders/notes for future components.

Do not assume every README statement is current. In particular, the root README still contains an old “initial architecture scaffold / runtime projects will be added” statement that is now stale because the API project and device deployment scripts exist. Update it when doing a documentation consistency pass.

---

## 4. Current API behavior

File: `apps/api/Program.cs`

- Reads `SENTINEL_PORT`; falls back to 8080 if missing or invalid.
- Binds Kestrel to `http://0.0.0.0:{port}`.
- Enables default/static file middleware.
- Explicitly maps `GET /` to `wwwroot/index.html` using `app.Environment.ContentRootPath`.
- If the HTML file is missing, returns a small diagnostic HTML page saying the interface file could not be found.
- `GET /health` returns JSON with status, application, version, node, port and UTC timestamp.
- `GET /api/node` returns name, version, detected LAN IPv4 addresses, port and running status.

Current endpoints:
- `http://<node-ip>:8080/` — dashboard.
- `http://<node-ip>:8080/health` — health JSON.
- `http://<node-ip>:8080/api/node` — node information JSON.

Current API version shown in code/UI: **0.1.0**.

The API is still a minimal status server. There are no user, message, authentication, persistence, or encryption endpoints yet.

---

## 5. Dashboard state

File: `apps/api/wwwroot/index.html`

- Turkish responsive dark-mode dashboard.
- Displays online/offline data from `/health` and `/api/node`.
- Shows version, port, node name and detected local addresses.
- Builds local address links dynamically from the browser hostname and node IP list.
- Explicitly warns that end-to-end messaging and encryption are not yet enabled.
- Visually confirmed on iPhone Safari in the latest screenshot.

Earlier issue:
- Safari initially attempted to download a `document.txt` response rather than render a page.
- Root route was changed to explicitly return HTML.
- A subsequent screen showed “Arayüz dosyası bulunamadı.”
- Launcher was then corrected to start from `/opt/sentinel`, aligning the process working directory/content root.
- Latest screenshot now shows the complete dashboard. Do not reopen this issue unless it recurs.

---

## 6. Termux lifecycle commands and important scripts

Desired user commands:
- `sentinel start`
- `sentinel status`
- `sentinel stop`
- `close sentinel` (shell function defined by installer)

### 6.1 Latest launcher fix — important

File: `fix-launcher.sh`

The latest version:
- Checks that `/opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll` exists in Debian.
- Writes the Termux-side `$PREFIX/bin/sentinel` launcher.
- Starts PRoot/Debian in the background using `nohup`.
- Uses working directory `/opt/sentinel` before executing the .NET DLL.
- Writes logs to `$HOME/.sentinel-proot.log`.
- Uses HTTP health checks on `127.0.0.1:8080/health` to confirm startup.
- `status` checks HTTP health, not merely a stale PID file.
- `stop` scans Termux `ps -ef` output for the exact .NET child process command and excludes the PRoot wrapper and awk process.
- Sends TERM, waits, and if necessary re-scans and sends KILL.
- Confirms that the HTTP health endpoint no longer responds.
- User confirmed this stop fix worked.

Known process-debugging lesson:
- An earlier broad process regex matched both the PRoot wrapper PID and the actual .NET child PID.
- The actual process list showed a PRoot parent and a .NET child. The broad match made stop behavior unreliable.
- Android's `ps -A -o PID,ARGS` format was not supported as expected; `ps -ef` worked.
- Do not regress to a broad `pkill -f Sentinel.Api.dll` or a regex that kills the PRoot wrapper indiscriminately.

### 6.2 Installer caveat — must fix before recommending a fresh install

File: `install-termux.sh`

This is the original installer and currently contains an **older embedded launcher**:
- It uses `$HOME/.sentinel-termux.pid` and `$HOME/.sentinel-termux.log`.
- Its stop branch uses a broad `pkill -f "[S]entinel.Api.dll"` inside Debian and is not the same as the verified latest `fix-launcher.sh`.
- It does not embed the latest exact .NET-child process matching logic from `fix-launcher.sh`.

Therefore:
- Existing phone setup was corrected by running `fix-launcher.sh`.
- **Do not tell the user to rerun the full installer as-is.**
- Before calling the installer stable or recommending a clean reinstall, update its embedded launcher to match the latest tested `fix-launcher.sh` behavior, then test both fresh install and upgrade paths.

### 6.3 Updater caveat

File: `update-web.sh`

Intended flow:
1. Stop SENTINEL.
2. Download main branch archive inside Debian.
3. Copy API source to `/opt/sentinel/src`.
4. Build Release.
5. Copy web assets and build output into the runtime directories.
6. Start SENTINEL.

This updater was created during the dashboard deployment work but has **not been fully revalidated end-to-end after the content-root and launcher fixes**. Review its paths carefully before relying on it. Ensure it deploys the complete build output and static files to the exact runtime layout, preserves required configuration/data, checks build success, and does not leave a partially updated deployment if a step fails.

### 6.4 Diagnostic script

File: `test-com.sh`

Keep this as the single evolving diagnostic script. Its current version is focused on stop/process diagnostics:
- Prints Termux `ps -ef` entries matching Sentinel.Api.dll.
- Shows matching process IDs/arguments.
- Checks `/health` on port 8080.
- Checks the launcher PID file.

Next improvement: turn it into a compact general smoke test:
1. Show process information.
2. Check `/health`.
3. Check `/api/node`.
4. Check homepage HTTP status and Content-Type.
5. Check homepage body contains the expected SENTINEL title/dashboard marker.
6. Check deployed `/opt/sentinel/wwwroot/index.html` exists inside Debian.
7. Report pass/fail clearly and avoid killing or changing the running service.

### 6.5 Known install command pattern

The user has previously run remote scripts in Termux with a pattern like:

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/fix-launcher.sh?v=$(date +%s)" | bash
```

The cache-busting query was used to avoid stale raw GitHub content. When giving a command, ensure it matches the actual script purpose and current repo state.

---

## 7. Network and hotspot constraints

- SENTINEL binds to `0.0.0.0:8080`, so it listens on available IPv4 interfaces.
- The server process does **not** create a Wi-Fi network by itself.
- On the unrooted LG V20 / Android 8 setup, hotspot activation is currently a manual Android action.
- The successful test was: user enabled Android hotspot → iPhone joined that Wi-Fi → iPhone opened the SENTINEL node IP and port.
- The server and clients only need a shared reachable LAN; internet access is not required.
- A LAN IP such as `192.168.111.3` can change after reconnecting or changing hotspot/router. Always read the current `/api/node` response or dashboard.
- Do not claim automatic hotspot management, captive portal, automatic discovery, or mesh networking yet.

---

## 8. Work completed — chronological record

### Foundation and device feasibility
- Chose the name **SENTINEL** for the emergency offline communication/server project.
- Created/used GitHub repository `denisgoksel/Sentinel`.
- Established initial architecture and threat-model/roadmap documentation.
- Set LG V20 (LG-H990) as the first experimental host.
- Installed Termux, PRoot-Distro and Debian ARM64 userland.
- Worked around PRoot assertion crashes with `PROOT_NO_SECCOMP=1`.
- Installed .NET 10 in Debian.
- Built the ASP.NET Core API successfully.

### Network and runtime tests
- Tested Python socket binding on several ports; binding worked in the PRoot environment.
- Confirmed Kestrel can listen on `0.0.0.0:8080`.
- Diagnosed background PRoot lifecycle behavior and changed launcher to use Termux-side nohup/background startup plus HTTP readiness checks.
- Confirmed `/health` and `/api/node` responded.
- User manually enabled the LG V20 hotspot and connected an iPhone.
- Confirmed access from the iPhone over the local Wi-Fi network without internet.

### Dashboard
- Built the first responsive Turkish dashboard in `wwwroot/index.html`.
- Diagnosed Safari serving/download behavior and explicitly mapped the root route to HTML.
- Diagnosed missing static UI file caused by runtime content-root/deployment layout.
- Updated launcher working directory to `/opt/sentinel`.
- Latest user screenshot confirms the dashboard renders, shows SENTINEL online, version 0.1.0, port 8080 and the current local IP address.

### Lifecycle / stop debugging
- Diagnosed why the old stop command did not reliably stop the service.
- Identified PRoot wrapper PID and .NET child PID separately.
- Reworked `fix-launcher.sh` to target only the actual .NET child process.
- User confirmed: **“Ok durdu kanka.”**
- After that, the dashboard was shown live in Safari.

---

## 9. Task list — ordered from simple to complex

### A. Stabilize the working prototype (next immediate work)

- [ ] **A1 — Run the consolidated smoke test.** Update the existing `test-com.sh` to test process, `/health`, `/api/node`, root HTML, Content-Type, expected HTML marker and deployed index file. Do not create another diagnostic file.
- [ ] **A2 — Verify lifecycle repeatedly.** Test `sentinel start`, `sentinel status`, `sentinel stop`, then `sentinel status` again. Confirm start is idempotent and stop leaves no responding health endpoint.
- [ ] **A3 — Fix installer/launcher drift.** Make the embedded launcher in `install-termux.sh` consistent with the tested `fix-launcher.sh`. Preserve the user's existing installation and avoid a destructive reinstall.
- [x] **A4 — Validate `update-web.sh` on LG V20.** User ran the staged updater successfully; `sentinel start` and HTTP health check returned OK. Rollback path has not been deliberately fault-injected.
- [x] **A5 — Make port configuration coherent.** For the current LG V20 prototype, explicitly fixed the API port at 8080 and documented the same port across API, launcher, health checks and update flow. Configurable ports are deferred until centralized configuration is introduced.
- [x] **A6 — Verify diagnostics/logging on LG V20.** User confirmed launcher/API update succeeded and `sentinel logs` showed `HTTP GET /health responded 200 in 1.6 ms`. Basic request logging is device-verified; log rotation threshold behavior and longer-term retention are not yet stress-tested.

### B. Make the phone node dependable

- [ ] **B1 — Confirm current network address dynamically.** Use `/api/node`; do not assume a fixed IP.
- [ ] **B2 — Test screen-off operation** for increasing periods (short, 30 minutes, several hours) and record failures.
- [ ] **B3 — Test Android battery optimization/background restrictions** and document the minimum user settings needed.
- [ ] **B4 — Test hotspot behavior** when the phone screen is off, when clients disconnect/reconnect, and after hotspot restart.
- [ ] **B5 — Test recovery** after stopping/restarting the app, closing Termux, and rebooting the phone.
- [ ] **B6 — Measure idle CPU/RAM, temperature, battery drain and storage use.**
- [ ] **B7 — Add a safe persistent data directory** outside ephemeral build/source folders; document backup/export before storing real user data.
- [ ] **B8 — Decide whether manual hotspot activation is acceptable for the first pilot.** Do not promise programmatic hotspot control without a tested Android permission/API path.

### C. Establish a clean application foundation

- [x] **C1 — Review and update stale README statements** so repository docs match the now-existing API and tested phone deployment.
- [x] **C2 — Create a .NET solution structure** without prematurely splitting into many projects.
- [x] **C3 — Add configuration binding and validation** for node name, port, data path and environment.
- [ ] **C4 — Add structured health/readiness checks.** Distinguish process alive from persistence/network readiness as components are introduced.
- [x] **C5 — Add automated unit/integration tests** for the endpoints and core services. The 12-test xUnit suite passed on MacBook Air M4 on 2026-12-22, including SQLite message-store tests.
- [ ] **C6 — Add version/build metadata** so the dashboard and diagnostics identify the deployed build/commit.
- [ ] **C7 — Complete SQLite persistence hardening.** Message write/read and API process-restart durability are verified on Mac and LG V20. Backup/restore implementation and isolated LG V20 backup → integrity check → staged restore are verified; 17 automated tests pass on Mac. Crash/power-loss behavior and longer endurance remain open.

### D. First useful communication feature (single node)

- [x] **D1 — Define the first messaging domain model** (conversation/message identifiers, sender/recipient, text body, UTC timestamps and accepted status). See `docs/MESSAGING-PROTOCOL.md`. User/authentication entities remain a later security milestone.
- [x] **D2 — Define the initial message HTTP contract and validation** (`POST /api/messages`, recipient read contract, limits, idempotency and response semantics). See `docs/MESSAGING-PROTOCOL.md`.
- [ ] **D3a — Provision node HTTPS and a usable offline certificate-trust/bootstrap flow.** Kestrel HTTPS listener, loopback-only HTTP health listener, validated certificate settings, launcher secret loading, local CA generator and bootstrap guide are committed; Mac build/runtime and iOS/Android trust tests remain pending. Do not send credentials or bearer tokens over plain HTTP.
- [ ] **D3 — Implement offline invitation-based enrollment, password authentication, hashed opaque device sessions and revocation** as specified in ADR 0002.
- [ ] **D4 — Enforce server-side authorization**; derive sender identity from the authenticated session, scope reads to the authenticated user and check conversation membership.
- [ ] **D5 — Implement direct text messaging** between two authenticated clients; current API is a storage/HTTP foundation only, not yet a client-to-client experience.
- [x] **D6 — Persist messages before returning an “accepted” acknowledgement.** Mac verified: POST 201, exact retry 200, conflicting ID reuse 409. LG V20 verified: message write/read and persistence across API restart.
- [x] **D7 — Keep “accepted by server” distinct from “delivered to recipient”.** API reports `accepted`; no delivery claim or delivery state is implemented.
- [ ] **D8 — Add SignalR for live updates after the durable message path works.**
- [ ] **D9 — Test two or more clients on the same LAN with WAN disconnected.**
- [x] **D10 — Verify messages survive server restart and can be read again.** Verified on Mac with the same persistent `SENTINEL_DATA_DIR` and on LG V20 using `sentinel stop` / `sentinel start`; GET returned the original message after restart. Actual browser/client recovery UX remains part of D5/E.

### E. Offline client experience

- [ ] **E1 — Build the web client as an installable PWA.**
- [ ] **E2 — Cache only the app shell/static assets for offline launch.**
- [ ] **E3 — Add a local outbox for messages composed while disconnected.**
- [ ] **E4 — Synchronize queued messages safely after reconnect.**
- [ ] **E5 — Display truthful states: queued locally, accepted by server, delivered, failed.**
- [ ] **E6 — Protect sensitive data in browser storage; do not cache message bodies insecurely.**
- [ ] **E7 — Test browser refresh, app restart, device restart and intermittent connectivity.**

### F. Security and privacy

- [ ] **F1 — Update the threat model against the implemented flows.**
- [ ] **F2 — Establish node identity and a trusted enrollment/bootstrap process.**
- [ ] **F3 — Add TLS/local certificate trust strategy where practical.**
- [ ] **F4 — Design end-to-end encryption and key lifecycle before claiming E2EE.**
- [ ] **F5 — Add rate limits, payload limits, replay protection and abuse controls.**
- [ ] **F6 — Ensure logs never contain message bodies, passwords, tokens or private keys.**
- [ ] **F7 — Add audit events for security-sensitive actions.**
- [ ] **F8 — Test unauthorized access, revoked users, invalid tokens and malformed requests.**

### G. Portable deployment

- [ ] **G1 — Test publishing the same API for Linux ARM64.**
- [ ] **G2 — Test the same application on a conventional Linux x64 server.**
- [ ] **G3 — Add systemd service deployment and documented environment configuration.**
- [ ] **G4 — Add Windows hosting/service instructions.**
- [ ] **G5 — Add Dockerfile and Compose for hosts with a working container engine.**
- [ ] **G6 — Test identical API and database behavior across deployment targets.**
- [ ] **G7 — Document upgrades, rollback, persistent volumes and backup/restore.**

### H. Multi-node resilience and emergency coordination

- [ ] **H1 — Define stable node IDs and peer trust.**
- [ ] **H2 — Implement local discovery (mDNS where available plus manual address fallback).**
- [ ] **H3 — Treat discovery only as discovery, never as authentication.**
- [ ] **H4 — Design durable store-and-forward between trusted nodes.**
- [ ] **H5 — Add idempotent delivery, bounded retries, backoff and replay protection.**
- [ ] **H6 — Test partitions, reconnection, duplicate delivery and clock skew.**
- [ ] **H7 — Add incident creation, membership, roles and operator audit views.**
- [ ] **H8 — Evaluate mesh routing only after node federation and store-and-forward are reliable.**

### I. Pilot readiness

- [ ] **I1 — Endurance/load testing on target hardware.**
- [ ] **I2 — Power-loss, disk-full, corrupt database and recovery tests.**
- [ ] **I3 — Backup/restore drill.**
- [ ] **I4 — Independent security review.**
- [ ] **I5 — Document supported device/server profiles and known limitations.**
- [ ] **I6 — Do not call the system production-ready until these gates pass.**

---

## 10. Suggested next session — exact starting point

Start with **A1: consolidate `test-com.sh` into a read-only smoke test**. The last visible user result proves the dashboard rendered, but a repeatable script should verify that the deployed files, API endpoints and HTTP response all agree.

Recommended order for the next session:
1. Fetch only `test-com.sh`, `Program.cs`, `index.html`, `fix-launcher.sh` and `install-termux.sh` if the task requires them.
2. Update the existing `test-com.sh` rather than adding a new diagnostics file.
3. Give the user one Termux command to download/run the script.
4. Inspect the output before changing installer or updater.
5. Then fix the installer drift and updater with minimal, testable changes.

Do not start messaging, database or encryption implementation until the basic runtime/update/restart behavior is stable.

---

## 11. Technical cautions and decisions to preserve

- .NET target is currently `net10.0`; do not silently change target framework.
- Current runtime path on the phone: `/opt/dotnet/dotnet`.
- Current app path: `/opt/sentinel`.
- Current deployed DLL: `/opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll`.
- Current deployed static content path expected by root handler: `/opt/sentinel/wwwroot/index.html`.
- Current default port: `8080`.
- Current listener: `http://0.0.0.0:8080`.
- Current health check: `http://127.0.0.1:8080/health`.
- PRoot commands/scripts must export `PROOT_NO_SECCOMP=1` on this device.
- The latest tested stop logic is in `fix-launcher.sh`, not yet mirrored into the old installer.
- The updater must not delete or overwrite future persistent data.
- No real user data, credentials, tokens, certificates or private keys belong in Git.
- No license has been selected yet; repository currently says all rights reserved until a license is added.

---

## 12. Session handoff rule

At the start of a future SENTINEL session:
1. Read this file first.
2. Treat the **verified state** section as the current baseline unless the user reports a newer result.
3. Check the exact relevant source file only when changing/debugging it; do not re-read the whole repository by default.
4. After every meaningful implementation or test, update this file: mark completed items, add the test result/date, record changed paths and commit, and move the next task forward.
5. Keep completed items as historical facts; never mark an item complete merely because code was written.


---

## 13. New architectural requirement — every device can be a cooperative node

**Added from the user's explicit direction on 2026-12-21. This is a core requirement, not a future nice-to-have.**

The user wants SENTINEL to go beyond a central server/client model:

- Every participating phone, laptop, or server should be able to operate as a **SENTINEL node**.
- A node can request data, serve data it is authorized to share, relay traffic for other nodes, and optionally cache content.
- This applies not only to messaging. It also applies to general content/data access. Example: a user requests a Wikipedia information page, but the local Wi-Fi path to the main node is slow or congested; nearby nodes that already have the page or its chunks should be able to provide those parts, reducing repeated transfers over the bottleneck.
- Nodes should cooperate to move data across the local network. A device may act as a client for one request and a relay/cache/server for another.
- The system should adapt to node availability, link quality, bandwidth, storage, battery and device capability. Do not assume every device can or should relay every request.
- A node must never become a trusted relay merely because it joined the same Wi-Fi. Node identity, authorization, content integrity and privacy controls are required.

### Architecture implications

This points toward a **hybrid peer-to-peer, content-distribution and delay-tolerant networking design**, not a single central API server.

Concepts to evaluate during protocol design:
1. **Node identity and capabilities:** stable node ID, authenticated enrollment, advertised capabilities (serve/cache/relay), resource limits and revocation.
2. **Neighbor/link discovery:** discover reachable peers and measure link quality; discovery is not trust.
3. **Content identifiers and chunking:** identify immutable/versioned content and split large objects into independently verifiable chunks.
4. **Distributed content cache:** nodes advertise which content/chunks they hold; use hashes to verify every chunk and the assembled object.
5. **Request routing:** find the best available source or path; avoid uncontrolled broadcast/flooding and duplicate request storms.
6. **Cooperative transfer:** allow different chunks to come from different authorized peers when useful; schedule around bandwidth and battery constraints.
7. **Relay forwarding:** nodes forward traffic hop-by-hop only when policy, trust and resource limits allow it.
8. **Store-carry-forward:** if no end-to-end path exists, a node may hold a queued message/content bundle and forward it when a suitable peer becomes reachable.
9. **Data policy:** distinguish public/cacheable content (e.g. approved offline reference pages) from private messages and sensitive data. Private messages must not be opportunistically cached or exposed to arbitrary relays.
10. **Operations:** node health, cache usage, queue depth, bandwidth usage, battery/thermal constraints, relay opt-in and abuse protection.

### Important technical distinction

- **Cooperative caching / chunk distribution** can reduce repeated downloads and may improve throughput when content is already present on nearby peers.
- **Multi-hop relaying** can extend reach where nodes have usable links between them.
- **Store-carry-forward / DTN** can deliver data despite intermittent connectivity, but adds delay and does not guarantee immediate access.
- None of these mechanisms can create bandwidth that does not exist. If all devices share one congested Wi-Fi radio/channel or one weak uplink, relaying every byte through extra hops can make performance worse. The protocol must measure link capacity and choose direct, cached, parallel, or relayed delivery based on actual conditions.
- A local peer cache can serve a previously fetched Wikipedia page without reaching the internet, but it cannot fetch a page that no node has and that has no available upstream connection. Content freshness/licensing and cache expiry also need explicit policy.
- Chunking across peers requires integrity checks, source authentication, version/freshness metadata, and safe handling of incomplete or malicious chunks.

### Proposed staged implementation — do not jump directly to mesh

- [ ] **N1 — Define node roles and capability model:** requester, origin/source, cache, relay, gateway; roles may overlap on one device.
- [ ] **N2 — Define trust/enrollment:** node identity, authorization, revocation and explicit relay/cache participation.
- [ ] **N3 — Define a minimal peer protocol:** neighbor discovery, capability exchange, health/link metrics and request IDs.
- [ ] **N4 — Build a controlled two-node proof:** two SENTINEL instances can discover each other and exchange a small test object with hash verification.
- [ ] **N5 — Add a local content cache:** cache a public test page/object and serve it to another node; verify cache hit without origin access.
- [ ] **N6 — Add chunked transfer:** split a test object, verify chunks independently and resume incomplete downloads.
- [ ] **N7 — Add multi-source transfer:** obtain different chunks from two or more peers only when measured link quality makes it beneficial.
- [ ] **N8 — Add relay routing:** route a request through an intermediate node and enforce hop limits, loop prevention and authorization.
- [ ] **N9 — Add store-carry-forward:** queue bundles when peers are unavailable and resume when connectivity returns.
- [ ] **N10 — Integrate messaging over the same node transport:** preserve durable acceptance and delivery acknowledgements; private message payloads remain end-to-end protected.
- [ ] **N11 — Test under constrained Wi-Fi:** compare direct transfer, cache hit, multi-source and relay paths; measure throughput, latency, retries, battery and CPU.
- [ ] **N12 — Add external content gateway policy:** optional controlled internet gateway for fetching Wikipedia/reference content when WAN exists; define cache freshness and offline behavior.

### Design references to investigate (not adopted decisions)

- Information-Centric Networking (ICN): name-based content requests, pending-interest state, forwarding hints and content stores.
- Cooperative/P2P caching: nearby peers serve content already obtained, reducing repeated traffic over constrained links.
- Delay-Tolerant Networking (DTN): store-carry-forward when an end-to-end path is unavailable.
- Mesh routing: multi-hop forwarding across neighboring devices, with loop control and routing metrics.

These are research directions, not a decision to adopt a particular existing protocol or library. Choose only after requirements and LG V20 resource limits are measured.

### Next-session reminder

When the user says **“yarın kaldığımız yerden devam edelim”** or asks to resume SENTINEL, read this task list and explicitly retain this requirement in the working plan. Do not continue as if SENTINEL were merely a central messaging server. Start with the existing stabilization tasks (A1 onward), but keep the node-to-node cooperative architecture as a first-class design constraint while stabilizing the prototype.


---

## 14. MacBook Air M4 development environment — verified 2026-12-21

The user has now configured the MacBook Air M4 as a SENTINEL development/test machine.

Verified by user-run commands:
- .NET 10 SDK installed; project root contains a global.json pinning SDK 10.0.405 (the user ran dotnet new globaljson --sdk-version 10.0.405 --roll-forward latestFeature).
- dotnet build apps/api/Sentinel.Api.csproj completed successfully for target net10.0; output DLL: apps/api/bin/Debug/net10.0/Sentinel.Api.dll.
- Local API GET /health returned status ok, application SENTINEL, version 0.1.0, node Deniz-MacBook-Air, port 8080.
- Local API GET /api/node returned name SENTINEL, version 0.1.0, address 192.168.111.5, port 8080, status running.
- User opened the Mac-hosted dashboard successfully from another device using the Mac LAN address. This confirms cross-device LAN access to the dashboard from the Mac host.

Important SDK note:
- Homebrew has both casks listed: dotnet-sdk@10 and dotnet-sdk. Removing the unversioned cask caused the dotnet command link to disappear temporarily; reinstalling the .NET 10 cask restored a dotnet executable, but the user later observed dotnet --version returning 11.0.101.
- The project was then pinned to SDK 10.0.405 using global.json, and the successful build confirms the intended .NET 10 SDK was selected in the repository.
- Do not manually delete SDK directories or Homebrew-managed symlinks. Check dotnet --version from the repository root; the global.json pin should select 10.0.405 there.

Mac verification scope:
- Build, health endpoint, node endpoint and browser access over LAN are verified.
- This does not yet prove Mac auto-start/service installation, deployment packaging, persistence, messaging, peer discovery, or multi-node data exchange.

Next immediate project task remains A1: improve the existing test-com.sh into a read-only smoke test for the LG V20 deployment. Preserve the cooperative multi-node architecture requirement in section 13.


### A1 implementation update — 2026-12-21

- Updated the existing `test-com.sh` on `main` as a read-only smoke test; no new diagnostic file was added.
- It checks the Termux-visible .NET process (warning only if process listing differs), `/health`, `/api/node`, dashboard HTTP 200 + `text/html` + SENTINEL marker, deployed Debian `wwwroot/index.html`, and reports PASS/FAIL/WARN totals.
- It uses temporary response/header files and removes them on exit. It does not start, stop, or modify the SENTINEL service.
- GitHub commits: `6ae70c4158c6565cb4121e80f0c4b588fbc87cd4` (smoke-test implementation), followed by small cleanup/fix commits `fa252203586efec518078ec3f59eba81963212ca` and `7b9a3bb631e67be6a9592c60e2c4916b17d4970f`.
- **Status: implementation committed; not yet verified on the LG V20.** Keep A1 unchecked until the user runs it in Termux and the output is reviewed.
- Current run command: `curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/test-com.sh?v=$(date +%s)" -o test-com.sh && bash test-com.sh`


### Termux copy/paste command sheet — 2026-12-21

- Added `docs/TERMUX-COMMANDS.md` so the user can open one GitHub file and copy/paste common Termux commands without retrieving them from chat.
- Includes the A1 read-only smoke-test command, `sentinel status/start/stop`, and the local node endpoint check. Destructive/service-stopping commands are clearly labeled.
- Commit: `c21fb8ef3066739711ada3aa82bef793ddd7fb8f`.
- File URL: https://github.com/denisgoksel/Sentinel/blob/main/docs/TERMUX-COMMANDS.md


### A1 — LG V20 smoke test verified — 2026-12-21

- User ran the updated `test-com.sh` on the LG V20 / Termux while SENTINEL was running.
- Result: **5 PASS | 0 FAIL | 0 WARN**; script reported `SMOKE TEST: BASARILI`.
- Verified .NET process: PID 23223, parent/launcher PID file: 23216; process command targets `/opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll`.
- `/health`: HTTP 200, status `ok`, application `SENTINEL`, version `0.1.0`, port `8080`.
- `/api/node`: HTTP 200, node `SENTINEL`, address `192.168.111.3`, port `8080`, status `running`.
- Dashboard `/`: HTTP 200, `Content-Type: text/html; charset=utf-8`, SENTINEL marker found.
- Debian deployment file `/opt/sentinel/wwwroot/index.html` exists and is non-empty.
- **A1 is complete and verified on the target device.** This test was read-only and did not change service state.

### Next: A2 — lifecycle repeatability

- Next test is start/status/stop/status and start idempotency on LG V20. Keep the commands in `docs/TERMUX-COMMANDS.md` so the user can copy/paste from GitHub.
- Do not mark A2 complete until the user reports the observed output and the final status check confirms the health endpoint no longer responds after stop.


### A2 — Lifecycle repeatability user-reported — 2026-12-21

- User reports having checked the complete A2 sequence (start, status, second start/idempotency, status, stop, final status) and observed no abnormal behavior.
- Marked A2 complete based on user confirmation. Exact command output/PID counts were not provided, so retain the distinction that this is user-reported verification rather than independently captured logs.

### A3 — Installer launcher alignment — implementation updated, device validation pending

### A3 — Installer launcher source re-aligned — 2026-12-21

- A fresh read of `main` showed that `install-termux.sh` still contained the older launcher despite the earlier handoff note saying it had been aligned. The checked-in file had the broad `pkill` stop implementation and lacked the current `logs`/rotation behavior.
- Corrected the actual checked-in installer by replacing its embedded launcher with the current `fix-launcher.sh` implementation: exact .NET child-process matching, TERM/KILL fallback, HTTP readiness checks, timestamped logs, rotation and `sentinel logs`.
- Commit: `7055b95c257dfdc1465851f4efb096c06071fd6a`.
- **Still unverified:** do not run the installer on the working LG V20. A safe clean-install/upgrade test is still required before A3 is complete.

### C1 — README prototype status corrected — 2026-12-21

- Replaced the stale claim that the repository contains only an initial scaffold with the actual API/dashboard endpoints, experimental LG V20 deployment status, current limitations and basic .NET 10 development commands.
- Commit: `a8b1d02730e018ed68e579da3a7d11a1e7c76c81`.


- Updated the embedded launcher in `install-termux.sh` to match the tested `fix-launcher.sh` lifecycle behavior: `.sentinel-proot.pid` / `.sentinel-proot.log`, HTTP readiness checks, app working directory `/opt/sentinel`, and exact .NET child-process matching that excludes the PRoot wrapper and awk process.
- Removed the old broad `pkill -f "[S]entinel.Api.dll"` stop behavior from the embedded launcher.
- Commits: `abd90421cf7589596e29cd23d3c1830fb0e8faf4` and awk escaping correction `395f2286bb778a54e0f427f0d688ec6da7d27fba`.
- **Not yet validated on a clean install or upgrade.** Do not rerun `install-termux.sh` on the user's working phone as a test: the current installer still rebuilds/replaces `/opt/sentinel` source contents. A safe isolated/fresh-install test path is needed before A3 can be marked complete.


### A4 — Guvenli guncelleyici hazirlandi; LG V20 testi bekliyor — 2026-12-21

- Rewrote `update-web.sh` as a staged update: source is downloaded and published while the current service is still running.
- The script verifies the published DLL and dashboard file before stopping the service.
- Deployment backs up the existing `src`, `wwwroot` and `bin/Release/net10.0` paths under `/opt/sentinel/.backup-<id>`, then moves the staged files into place.
- If deployment itself errors, its trap attempts to restore the previous directories. If the new service fails to start/answer health checks, the script restores the backup and attempts to restart the old version.
- Other paths (including any future data/config directories) are not targeted. Backups are intentionally retained; no automatic cleanup is performed.
- Updated `docs/TERMUX-COMMANDS.md` with the single copy/paste test command and warnings.
- Commits: updater `41fca335b51d7bfec8cf9d6effba4b98ee234cc6`; command sheet commit recorded in GitHub history after this update.
- **Status: code/documentation committed, not yet run on LG V20.** First run is a controlled device test; review full output before marking A4 complete.


### A4 — LG V20 guncelleme testi basarili — 2026-12-21

- User ran the new staged `update-web.sh` on the LG V20 through Termux.
- User confirmed: **"calisti http ok verdi"**.
- This confirms the update/build/deploy/restart path completed sufficiently for the new service to answer its HTTP health check.
- **A4 marked complete for the successful update path.** The rollback path has not been deliberately tested by inducing a failure; do not claim rollback itself is device-verified.


### A5 — Port yapilandirmasi tutarli hale getirildi — 2026-12-21

- Karar: mevcut LG V20 prototipinde port degistirilebilir olmayacak; tek port **8080** olarak sabitlendi.
- `apps/api/Program.cs`: `SENTINEL_PORT` ortam degiskeni kaldirildi; API artik 8080'e bind ediyor.
- Termux baslaticisi, updater ve saglik kontrolleri zaten 8080 kullaniyordu; boylece tum katmanlar ayni portta.
- `docs/TERMUX-COMMANDS.md` bolum 5 ve yeni bolum 8 bu karara gore guncellendi.
- Commit: API `4cbf37f75d47af04a565041e2d2a796790d752d9`; komut dosyasi commit'i GitHub'a ayri kaydedildi.
- **Kod/dokumantasyon tamam; LG V20'de yeni build ve HTTP testi bekleniyor.** A5'in cihaz dogrulamasi, bir sonraki guvenli guncelleme calistirmasinda yapilacak.


### A5 — LG V20 port dogrulamasi basarili — 2026-12-21

- User applied the update and ran `sentinel status`, `/health` and `/api/node`.
- All responses were successful; both JSON endpoints reported `port: 8080`.
- Node address reported: `192.168.111.3`.
- `sentinel status` confirmed HTTP OK on port 8080.
- **A5 complete and device-verified.**


### A6 — Loglama uygulandi; LG V20 dogrulamasi bekliyor — 2026-12-21

- apps/api/Program.cs now logs application start/stop, HTTP method, path, status code and elapsed time.
- Query strings, headers, cookies, request/response bodies and message content are deliberately excluded. Unexpected request failures log TraceId and exception type, not exception message.
- Framework hosting request diagnostics are filtered to Warning to avoid duplicate verbose request lines.
- fix-launcher.sh now timestamps Termux-side lifecycle events, appends process output to $HOME/.sentinel-proot.log, exposes sentinel logs (last 100 lines), and rotates old logs on startup when the active file is at least 512 KiB, retaining .log.1 and .log.2.
- Rotation occurs at the next start, so the active log can exceed 512 KiB during a long-running session; this is documented honestly and is not a strict real-time size cap.
- docs/TERMUX-COMMANDS.md section 10 contains the ordered launcher-update, app-update and log-inspection commands.
- Commits: API logging 6442ec9a07504b0b3d01cc8faf7825a19444ed68; launcher 3679c736a1f477275ddff8779461104f3db0f291; command sheet commit recorded in GitHub history.
- Status: implementation committed; LG V20 tests pending. Do not mark A6 complete until user runs section 10 and confirms logs appear and contain no query/body data.


### A6 — LG V20 loglama testi basarili — 2026-12-21

- User confirmed the Termux launcher and API update completed without issue.
- User inspected the final log line and reported: HTTP GET /health responded 200 in 1.6 ms.
- This verifies that an HTTP health request is being recorded with method, path, successful status code and elapsed time on the LG V20.
- A6 basic logging verification is complete. Log rotation under a deliberately large log file and long-duration retention remain untested.


## 16. Server-orchestrated network expansion — accepted design direction

The user clarified the intended flow: the nearby person/device does not manually configure a repeater. They choose "Expand the network" and tell the current SENTINEL server. The server coordinates the expansion and instructs an eligible relay node. The relay node's local SENTINEL agent carries out the network operations that its OS/hardware permit, then reports its actual state. The server updates topology and makes the new attachment point available.

Architecture boundaries:
- Server = control plane (authorization, candidate selection, relay instruction/configuration, topology and route coordination).
- Relay device = local execution point (OS-supported AP/hotspot requests, relay service, application-level forwarding; IP forwarding only when platform permissions support it).
- One-tap user experience does not mean remote privilege escalation: a cooperating SENTINEL agent and OS permissions are required on the relay device.
- Node capabilities are separate: client, accessPoint, relay, ipForwarding, storeForward, cache. AP support alone does not prove forwarding support.
- Relay participation requires consent, authenticated/scoped commands, revocation, health checks, and private-message confidentiality.
- docs/ARCHITECTURE.md section 9 records this model.
- This is an accepted design direction, not an implemented or device-tested feature.


### C2 — Root .NET solution added — 2026-12-21

- Added `Sentinel.sln` at the repository root and registered the existing `apps/api/Sentinel.Api.csproj` as the first project. No application source or deployment paths were moved.
- Updated the README build command to use `dotnet build Sentinel.sln -c Release`.
- Commits: solution `08318cbf0e7c96c60a1edc06ef71be3401fe3e79`; README `bdd138cbae7e485c5d6ed8707c34de593ecb1567`.
- **Status: complete and Mac-build-verified.** After pulling the solution and README commits to the MacBook Air M4, the user ran `dotnet build Sentinel.sln -c Release` and confirmed the build succeeded. This verifies the root solution and API project build together on the development machine; it does not change the LG V20 deployment verification status.


### C2 — MacBook Air M4 solution build successful — 2026-12-21

- User pulled the latest `main` branch to the MacBook Air M4 before building (correct order: pull, then build).
- User confirmed `dotnet build Sentinel.sln -c Release` completed successfully.
- **C2 complete.** Proceed to C3: centralized configuration binding and validation for node name, port, data path and environment. Keep the current LG V20 port-8080 behavior stable while designing the configuration change.


### C3 — Centralized configuration implementation committed — 2026-12-21

- Added `apps/api/Configuration/SentinelOptions.cs` as the single validated configuration model.
- Supported environment variables: `SENTINEL_NODE_NAME` (default `SENTINEL`, 1–64 printable characters), `SENTINEL_HTTP_PORT` (default `8080`, valid range 1–65535), `SENTINEL_DATA_DIR` (default platform LocalApplicationData/SENTINEL; relative paths resolve from the application content root), and `SENTINEL_LOG_LEVEL` (default `Information`, valid .NET log levels). `ASPNETCORE_ENVIRONMENT` continues to be handled by the ASP.NET Core host.
- Invalid values fail fast during startup with a clear configuration error. The data directory path is calculated but **not created** until persistence is implemented; no database or user data behavior was introduced.
- Updated `Program.cs` to use the same configured node name and port in Kestrel, `/health`, `/api/node` and startup/shutdown logs. Defaults preserve the existing SENTINEL name and port 8080.
- Updated `infra/config/sentinel.env.example`; clarified that .NET does not automatically load a `.env` file and these values must be exported by the shell/service environment.
- Commits: options `0ae987be836a3aa7972d8e8d14daf77b9a2db00a`; API integration `d35f8cec78ae9861311dc2f8b9bbdf57cf58c61d`; environment example commit recorded separately.
- **Status: implementation committed; Mac build/runtime validation pending.** Next verify default startup returns node SENTINEL/port 8080, custom environment values appear consistently in both endpoints, and invalid port/log-level values prevent startup. Do not deploy this configuration change to the LG V20 until Mac validation succeeds.


### C3 — MacBook Air M4 default and custom configuration checks — 2026-12-21

- User pulled the C3 implementation and ran the API with default settings. `/health` and `/api/node` both returned successfully with node `SENTINEL` and port `8080`.
- User then launched a second instance with `SENTINEL_NODE_NAME=SENTINEL-TEST` and `SENTINEL_HTTP_PORT=8081`. Both endpoints returned successfully with node `SENTINEL-TEST` and port `8081`.
- The Mac LAN address remained `192.168.111.5`; this is expected and unrelated to the configured HTTP port.
- **Still pending:** invalid-value fail-fast check (e.g. port `70000`) and, optionally, invalid log-level check. Keep C3 unchecked until invalid configuration is confirmed to prevent startup.


### C3 — Configuration validation fully verified on MacBook Air M4 — 2026-12-21

- Default configuration verified: `/health` and `/api/node` report node `SENTINEL`, port `8080`.
- Custom configuration verified: `SENTINEL_NODE_NAME=SENTINEL-TEST` and `SENTINEL_HTTP_PORT=8081` are reflected consistently by both endpoints.
- Invalid port verified: setting `SENTINEL_HTTP_PORT=70000` causes startup to fail immediately with `Invalid SENTINEL configuration: SENTINEL_HTTP_PORT must be an integer between 1 and 65535.`
- **C3 complete and Mac-runtime-verified.** The existing 8080 instance being active did not prevent this test: validation failed before the second instance attempted to bind a port.


### C4 — Liveness/readiness endpoints — Mac doğrulaması tamamlandı — 2026-12-21

- Added `GET /health/live` and `GET /health/ready`; the legacy `GET /health` contract remains unchanged.
- MacBook Air M4 üzerinde kullanıcı tarafından doğrulandı: `/health/live` HTTP 200 ve `status=alive`; `/health/ready` HTTP 200, `status=ready`, `configuration=ready`, `dashboard=ready`.
- This confirms the healthy-path endpoint behavior only. The missing-dashboard HTTP 503 branch is not yet runtime-tested.
- **C4 complete for the Mac healthy path.** LG V20 deployment validation remains separate and is not implied by this test.


### C5 — İlk API otomatik test projesi eklendi ve doğrulandı — 2026-12-22

- Added `tests/Sentinel.Api.Tests` targeting .NET 10 with xUnit and registered it in the root `Sentinel.sln`.
- Added configuration tests for defaults, custom node/port/log level, invalid ports, and relative data-directory resolution.
- Added readiness tests for dashboard-present and dashboard-missing states.
- Added `tests/Sentinel.Api.Tests/Usings.cs` with `global using Xunit;` after the first compile exposed missing xUnit namespace imports.
- User confirmed `dotnet test Sentinel.sln -c Release` completed successfully on the MacBook Air M4 on 2026-12-22.
- Scope of this verification: the current configuration/readiness test suite only. It does not verify the future messaging or SQLite implementation.

### D6 — SQLite-backed messaging slice verified on Mac — 2026-12-22

- Added Microsoft.Data.Sqlite 10.0.0 and pinned `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 to avoid the reported vulnerable 2.1.11 transitive native SQLite package. User's `dotnet list Sentinel.sln package --vulnerable --include-transitive` reported no vulnerable packages for either API or test project.
- Added `apps/api/Persistence/SqliteMessageStore.cs`; startup initializes `sentinel.db` in `SENTINEL_DATA_DIR`, creates the Messages table and recipient index.
- Added `POST /api/messages`: persists before acknowledgement; new row returns 201, identical retry returns 200, conflicting reuse of the ID returns 409.
- Added `GET /api/messages` with recipient filter, optional ISO-8601 cursor and bounded page size.
- Added SQLite store tests. User confirmed all 12 xUnit tests pass on MacBook Air M4.
- Mac HTTP verification: first POST returned 201; recipient GET returned the message; identical retry returned 200; changed payload with same ID returned 409; only one message remained.
- Mac process-restart verification: after API restart with the same `SENTINEL_DATA_DIR`, recipient GET returned the original message. D6 and the server-persistence portion of D10 are complete for Mac.
- Still unverified: LG V20 SQLite behavior, backup/restore, authenticated client-to-client messaging, delivery, SignalR and multi-node forwarding.
- Security warning: sender/recipient UUIDs are still caller-supplied identifiers, not authentication. Controlled development only; do not expose to untrusted LAN users or use for sensitive communications.

### D1–D2 — İlk mesajlaşma sözleşmesi tanımlandı — 2026-12-22

- Added `docs/MESSAGING-PROTOCOL.md` with the first single-node, text-only messaging scope, message fields, HTTP request/response contract, validation rules, idempotency behavior, SQLite schema direction, transaction boundary, implementation order and explicit security gate.
- The contract is a design artifact, not an implemented or tested messaging feature.
- First implementation target: SQLite-backed durable message acceptance. Authentication, authorization, SignalR, multi-node forwarding and end-to-end encryption remain out of scope for this first slice.

### D6 / D10 — LG V20 SQLite runtime and restart durability verified — 2026-12-22

- User deployed the current API to the LG V20; the updater's health check returned HTTP 200.
- On the phone, a test message was submitted to `POST /api/messages` and read back from `GET /api/messages` for its recipient.
- User stopped and restarted the service with `sentinel stop` and `sentinel start`.
- After restart, the recipient GET returned HTTP 200 and the original message JSON. This verifies SQLite runtime operation and message persistence across an API process restart on the LG V20.
- Together with the earlier MacBook Air M4 process-restart test, D10 is complete for both tested environments.
- Not verified by this test: backup/restore, abrupt power loss, long-duration endurance, authentication/authorization, secure client-to-client delivery, SignalR or multi-node forwarding.


### Security foundation — ADR 0002 accepted — 2026-12-22

- Added `docs/adr/0002-offline-identity-and-authorization.md`.
- Decision: HTTPS and a usable local certificate-trust/bootstrap flow are prerequisites; never transmit passwords, invitation secrets or bearer tokens over HTTP.
- Offline enrollment is operator-invitation-based, one-time and short-lived. First administrator provisioning is local; there is no default admin credential or public open registration.
- User identity and device sessions are separate. Passwords use a maintained adaptive password-hashing implementation; random opaque session tokens are stored only as hashes and can be revoked.
- Message sender identity comes from the authenticated principal, not request JSON. Reads and writes require server-side recipient/conversation membership checks.
- No custom cryptography, cloud identity dependency or E2EE claim. HTTPS protects transport to the node; E2EE remains a separate future design.
- Next order: D3a TLS certificate/trust bootstrap → D3 enrollment/authentication → D4 authorization → D5 authenticated client-to-client flow.
- Current HTTP message endpoints remain unauthenticated development endpoints. Do not expose them to untrusted LAN users or use them for sensitive communication.


### D3a — HTTPS / private-CA denemesi geri alındı — 2026-12-22

- İlk yaklaşım, her istemciye yerel Root CA yükletmeyi gerektirdiği için kullanım hedefiyle uyumlu bulunmadı.
- Kestrel HTTPS listener, TLS ortam değişkenleri, TLS secret yükleme, sertifika üretim script'i ve TLS kurulum dokümanı kaldırıldı.
- API tekrar tek HTTP portu 8080'de tüm yerel hotspot arayüzlerinde dinliyor.
- Bu HTTP sürümü yalnızca kontrollü yerel ağ prototipidir; gerçek kullanıcı parolaları veya hassas/özel mesajlar için kullanılmamalıdır.
- İleride kimlik doğrulama veya özel mesajlaşma eklenmeden önce iOS/Android istemcilerinde her kullanıcıya özel CA kurulumu gerektirmeyen taşıma güvenliği çözümü seçilip doğrulanmalıdır.


### 2026-12-22 — Ağ kapsamı daraltıldı; TLS/relay denemesi ertelendi

- Kullanıcı kararı: İlk SENTINEL sürümü yalnızca LG V20'nin yayınladığı tek hotspot kapsama alanındaki istemcilere hizmet verecek.
- Kapsam dışı: telefonlar arası hotspot zinciri, STA+AP eşzamanlılığına dayalı repeater, genel IP forwarding, multi-hop/mesh ve otomatik relay. Root'suz Android/iOS cihazlarda bunlar varsayılan özellik olarak kabul edilmeyecek.
- LG V20 ana sunucu + hotspot olarak kalır. Diğer cihazlar doğrudan bu hotspot'a bağlanan istemcilerdir.
- Yerel özel CA ve her istemciye sertifika kurma yaklaşımı iptal edildi. TLS listener, TLS yapılandırması, Termux TLS secret yükleme ve TLS bootstrap dosyaları kaldırıldı.
- API yeniden tek HTTP portu 8080'de tüm hotspot arayüzlerinde dinleyecek. Bu yalnızca kontrollü yerel ağ prototipidir; kimlik bilgileri veya hassas/özel mesajlar için kullanılmamalıdır.
- Kimlik doğrulama ve özel mesajlaşmadan önce sıradan iOS/Android istemcilerinde kullanıcıya CA yükletmeyen, uygulanabilir bir taşıma güvenliği yöntemi ayrıca seçilip gerçek cihazlarda doğrulanacak.
- Oluşturulmuş yerel CA/PFX dosyaları GitHub'a hiç eklenmedi. Mac'teki `~/.sentinel-tls` klasörü kullanıcı tarafından istenirse ayrıca silinebilir; repo değişikliği bu yerel dosyalara dokunmaz.

## 2026-12-22 — Human-friendly device codes and open multi-chat inbox

- Replaced the user-facing UUID exchange with an eight-digit numeric SENTINEL code allocated by the node and persisted in SQLite `Devices`.
- Added `POST /api/devices/register` and `GET /api/devices/code/{code}`. Re-registering the same browser/device UUID preserves its numeric code and updates its display name.
- Extended inbox message responses with sender display name and numeric code when the sender has registered.
- Replaced the single-peer chat page with a conversation list supporting multiple separate one-to-one chats.
- Unknown senders are allowed to message a recipient without being saved as a contact; their messages appear as new conversations and can be replied to or saved afterward.
- Saved contacts are a local convenience, not an allow-list. Group chats are not implemented.
- Added SQLite tests for stable code allocation, code lookup, display-name update, and sender metadata on inbox messages.
- Updated messaging protocol and README to describe the new model.
- Commits include: API contracts `ccced3e`, SQLite device directory `e8b5e45`, API routes `4a75775`, messaging UI `8eb69d8`, browser compatibility fix `0758749`, store tests `dd91e6f` / regex correction `43e7343`, protocol `762c610`, README `77a8cbd`.
- **Not yet verified:** build/test suite, update-web deployment on LG V20, existing database migration at runtime, numeric code display on both devices, add-contact lookup, unknown-sender inbox, and multi-contact conversations. Run `dotnet test Sentinel.sln -c Release` on Mac first, then deploy using the existing `update-web.sh` and verify on LG V20 + iPhone.
- Security remains prototype-only: numeric codes are public addresses, not secrets/authentication. HTTP messaging remains unauthenticated and needs rate limits/spam controls before untrusted use.

---

# 2026-12-22 — Ürün kapsamı ve geliştirme öncelikleri (kullanıcı tarafından onaylandı)

## Ürün vizyonu

SENTINEL; internet/WAN erişimi olmasa da aynı yerel Wi-Fi ağına bağlı cihazların iletişim kurabildiği, bilgiye ve önceden indirilmiş içeriklere erişebildiği, afet dayanıklılığı odaklı yerel bir platformdur. İlk hedef LG V20 + hotspot + doğrudan bağlı istemcilerdir. Bu sürüm mesh, multi-hop veya telefonlar arası hotspot zinciri değildir.

## Onaylanan ana modüller

1. **Bilgi Merkezi:** Wikipedia ve ansiklopedi arşivi; yerel arama ve makale görüntüleme. ZIM/Kiwix uyumlu arşiv biçimi değerlendirilecek.
2. **Pratik Bilgiler:** Videolar ve kısa eğitimler; tarifler, tamir içerikleri ve çevrimdışı kısa video akışı.
3. **Kütüphane:** PDF ve e-kitaplar; ayrıca seçilmiş teknik dokümanlar, kategoriler, arama ve okuma deneyimi.
4. **Acil Durum:** Hayati bilgiler ve rehberler; ilk yardım, deprem, yangın, temiz su, gıda güvenliği ve afet sonrası yaşam. Tıbbi/acil içerikler güvenilir kaynaklardan seçilecek ve gerektiğinde uzman incelemesi not edilecek.
5. **Haritalar:** Çevrimdışı konum bilgileri; indirilebilir bölgesel harita paketleri, önemli noktalar ve çevrimdışı rota/konum görüntüleme. Harita verisi ve lisans koşulları doğrulanacak.
6. **Mesajlaşma:** Yerel iletişim ağı; mevcut çalışan çoklu bire bir sohbet ve açık gelen kutusu korunacak. Grup sohbeti ve ekler sonraki geliştirmelerdir.

**Ana sayfa düzeni:** SENTINEL ana sayfası bu altı modülü yukarıdaki adlar ve sırayla sunar. Mesajlaşma ayrı `/messages.html` sayfasında çalışır; ana sayfadaki Mesajlaşma kartı bu sayfaya gider. Henüz geliştirilmemiş modüller açıkça “Modül hazırlanıyor” olarak gösterilir; çalışır özellik veya acil yardım hizmeti izlenimi verilmez.

## Öncelik ve bağımlılık sırası

- **P0 — Çalışan sistemi güvenceye al:** Mesajlaşma sürümünü koru; regresyon testleri, veritabanı yedekleme/geri yükleme ve sağlık kontrolleri.
- **P1 — Ortak altyapı:** Tek içerik kataloğu, metadata/kategori/etiket modeli, dosya depolama soyutlaması, microSD/dahili depolama seçimi, diskten akış/indirme, arama temeli, önbellek ve sistem depolama ölçümü.
- **P2 — İlk bilgi ürünleri:** Wikipedia arşivi ve arama; PDF kütüphanesi; temel acil durum rehberi.
- **P3 — Büyük medya/coğrafi veri:** Çevrimdışı haritalar ve pratik kısa video akışı.
- **P4 — Topluluk ve paylaşım:** Topluluk panosu ve dosya paylaşımı; mesajlaşma iyileştirmeleri.
- **P5 — Olgunlaştırma:** Yönetim arayüzü, güncelleme/senkronizasyon, kimlik/yetki, kötüye kullanım koruması, performans ve dayanıklılık testleri.

## Sprint 1 — Güvenli temel ve ortak içerik altyapısı

Sprint 1'in amacı: Yeni modüllerin hepsinin kullanacağı ortak içerik altyapısını kurmak; mevcut mesajlaşmayı bozmamak.

### Sprint 1 görevleri

- [x] **S1-01 — Mevcut mesajlaşma sürümünü sabitle ve regresyon testlerini tamamla (Mac doğrulaması).** Kullanıcı 2026-12-22 tarihinde LG V20/iPhone mesajlaşma akışını çalışır olarak doğruladı. MacBook Air M4 üzerinde `dotnet test Sentinel.sln -c Release` başarılı: 14 toplam, 14 başarılı, 0 başarısız, 0 atlanan. Bu, mevcut otomatik test kapsamını doğrular; yeni GitHub Actions hosted run ayrıca bekleniyor.
- [x] **S1-02 — SQLite yedekleme ve geri yükleme mekanizması (Mac + LG V20 doğrulandı).** `SqliteDatabaseBackup` SQLite online backup, `PRAGMA integrity_check` ve yeni dizine aşamalı restore kullanıyor. MacBook Air M4 Release testleri 17/17 başarılı. LG V20 Debian/ARM64 üzerinde gerçek sınıfla izole `/tmp/sentinel-backup-test` veritabanında yedek oluşturma, bütünlük kontrolü, yeni dizine geri yükleme ve kayıt okuma başarılı. Canlı SENTINEL verisine dokunulmadı. Yedekler otomatik silinmemeli.
- [x] **S1-03 — Ortak içerik kataloğu veri modeli.** `ContentItems`, `ContentCategories`, `ContentTags` ve `ContentItemTags` şemaları ile typed metadata kayıtları eklendi. Mac testleri ve LG V20 açılış/şema doğrulaması tamamlandı; mevcut mesaj ve cihaz kayıtları korundu. Ayrıntı: `docs/CONTENT-CATALOG.md`.
- [x] **S1-04 — Dosya depolama altyapısı.** `SENTINEL_CONTENT_DIR` ile yapılandırılabilir dosya kökü; GUID tabanlı opak anahtarlar, 64 KiB streaming, SHA-256/boyut hesabı, geçici dosyadan atomik taşıma ve iptal temizliği eklendi. SQLite `StorageKey` migration/index'i LG V20'de doğrulandı. CI 28/28 test başarılı; LG V20'de mesajlaşma regresyonu başarılı. MicroSD'nin gerçek kart yolu ayrıca doğrulanacak; bu, depolama soyutlamasının tamamlanmasından ayrı cihaz entegrasyonu işidir. Ayrıntı: `docs/CONTENT-STORAGE.md`.
- [x] **S1-05 — İçerik API sözleşmesi.** Salt-okunur listeleme, detay, kategori ve dosya akışı uçları; filtreleme, cursor pagination, güvenli hata davranışı, ETag/byte-range ve metadata-only davranışları tanımlandı. Anonim yazma/yükleme/silme uçları kimlik/yetki doğrulanana kadar kapalı. Sözleşme: `docs/CONTENT-API.md`. HTTP uçlarının uygulanması ayrı görevdir.
- [x] **S1-06 — Sistem/depolama sağlık bilgisi.** `GET /health/storage` salt-okunur şekilde toplam/boş alanı, içerik dizininin mevcutluğunu, katalogdaki içerik sayısını/boyutunu ve servis durumunu raporlar. Mutlak dosya yolları istemciye açılmaz; eksik depolama dizini `degraded` döndürür ve otomatik oluşturulmaz. `docs/HEALTH-STORAGE.md`. CI: health endpoint ve eksik depolama senaryoları başarılı.
- [x] **S1-07 — İçerik altyapısı testleri (mevcut temel kapsam).** Katalog şeması/ilişkiler/kısıtlar ve idempotency; dosya depolamada SHA-256/boyut, 256 KiB streaming read/write, iptal temizliği, güvenli anahtar, seçili dosyanın silinmesi ve mount yokluğu; depolama sağlık ölçümü, katalog yokluğu ve eksik dizin testleri eklendi. GitHub Actions testleri başarılı. Tam HTTP içerik API entegrasyon testleri, API uçları uygulandığında ayrıca yazılacak.

### Sprint 1 kabul kriterleri

- Mevcut mesajlaşma API/UI ve kalıcı mesajlar regresyona uğramaz.
- SQLite yedeği alınabilir ve temiz bir test ortamına geri yüklenebilir; gerçek kullanıcı verisi silinmez.
- Küçük metadata SQLite'ta, büyük medya dosyaları dosya sisteminde tutulur.
- Depolama dizini yapılandırılabilir ve microSD'ye yönlendirilebilir; microSD çıkarılmışsa kontrollü hata verilir.
- Büyük dosyalar RAM'e tamamen yüklenmeden aktarılabilir.
- Yönetici yazma/silme işlemleri kimlik doğrulama/yetkilendirme olmadan ağ istemcilerine açılmaz.
- Yeni altyapı için otomatik testler geçer; LG V20 üzerinde yapılmamış testler açıkça “bekliyor” olarak kalır.

### Sprint 1 dışı

Wikipedia/ZIM indirme ve indeksleme, PDF/video/harita içeriklerini doldurma, dikey video UI, topluluk panosu, grup sohbeti ve multi-hop/mesh bu sprintte uygulanmayacak. Bunlar ortak altyapı doğrulandıktan sonra ilgili sprintlerde ele alınacak.

## Durum notu

- Kullanıcı 2026-12-22 tarihinde mevcut mesajlaşma bölümünün çalıştığını doğruladı ve şimdilik kapsamını sabit tutmamızı istedi.
- Yukarıdaki ürün modülleri ve öncelik sırası kullanıcı tarafından onaylandı.
- Sprint 1: S1-01–S1-05 tamamlandı. S1-06 sistem/depolama sağlık bilgisi ve S1-07 içerik altyapısı testleri açık. MicroSD'nin gerçek kart yolu ayrıca cihaz üzerinde doğrulanacak.

### Sprint 1 başlangıç kaydı — 2026-12-22

- Sprint 1 başlatıldı.
- `.github/workflows/dotnet-ci.yml` eklendi. main push'larında, pull request'lerde ve manuel tetiklemede .NET 10 kurulumu, solution restore, Release test/build ve transitif paket güvenlik denetimi çalışacak.
- CI workflow commit: `775c5121ebca7d61aef299e8397164a669947be3`.
- GitHub Actions çalışması henüz doğrulanmadı; S1-01 otomatik test sonucu bekleniyor. Kullanıcı mevcut mesajlaşma akışının LG V20/iPhone üzerinde çalıştığını ayrıca doğruladı.
- S1-02 yedekleme/geri yükleme uygulaması ve Mac/LG V20 doğrulaması daha sonraki kayıtlarla tamamlandı. Sıradaki sprint görevi S1-03 ortak içerik kataloğu veri modelidir.


### S1-01 — Mac testleri başarılı — 2026-12-22

- Kullanıcı `git pull` sonrasında `dotnet test Sentinel.sln -c Release` çalıştırdı.
- Restore ve Release derlemesi başarılı.
- xUnit sonucu: 14 toplam, 14 başarılı, 0 başarısız, 0 atlanan; toplam terminal süresi 4,7 saniye.
- Kullanıcı mesajlaşma bölümünün cihazlar arasında çalıştığını daha önce doğruladı.
- **S1-01 tamamlandı (Mac otomatik testleri + kullanıcı cihaz smoke doğrulaması).** GitHub Actions hosted runner sonucu ayrı takip edilecek; bu yerel doğrulama onun yerine geçmez.

### S1-02 — SQLite yedekleme/geri yükleme ilk uygulaması — 2026-12-22

- Added `apps/api/Persistence/SqliteDatabaseBackup.cs`.
- Backup uses SQLite `BackupDatabase` online backup API so the snapshot is consistent with WAL-mode operation; raw `File.Copy` is explicitly avoided.
- Backup destination files are never overwritten. `VerifyBackup` runs `PRAGMA integrity_check`.
- Restore is staged into a new data directory and refuses to overwrite an existing `sentinel.db`. The operator must stop SENTINEL and switch `SENTINEL_DATA_DIR` only after verifying the staged restore.
- Added `tests/Sentinel.Api.Tests/SqliteDatabaseBackupTests.cs` for message preservation across backup/restore and refusal to overwrite existing backup/database files.
- Added `docs/SQLITE-BACKUP-RESTORE.md`. Backup/restore is intentionally not exposed as an HTTP endpoint because authenticated administrator authorization is not implemented.
- **Mac doğrulaması başarılı:** Kullanıcı `git pull && dotnet test Sentinel.sln -c Release` çalıştırdı; restore ve Release derlemesi başarılı, xUnit 17/17 geçti (0 başarısız, 0 atlanan; test süresi 0,9 sn, toplam işlem yaklaşık 3,2 sn).
- **LG V20 cihaz doğrulaması tamamlandı:** Kullanıcı, Debian/ARM64 üzerinde gerçek `SqliteDatabaseBackup` kaynak dosyasını kullanan ayrı .NET 10 test harness'ini çalıştırdı. İzole `/tmp/sentinel-backup-test/source/sentinel.db` içindeki `1|SENTINEL BACKUP TEST OK` kaydı yedeklendi, `PRAGMA integrity_check` doğrulamasından geçti, `/tmp/sentinel-backup-test/restored` dizinine geri yüklendi ve aynı kayıt geri okundu. Terminal sonucu: `BAŞARILI: Yedekleme ve geri yükleme testi geçti.` Canlı `/opt/sentinel` kurulumu ve gerçek kullanıcı verisi kullanılmadı.


### S1-02 — Mac testleri başarılı — 2026-12-22

- Kullanıcı `git pull` ile `0168af2` commit'ine güncelledi.
- `dotnet test Sentinel.sln -c Release`: restore ve Release derlemesi başarılı; xUnit 17 toplam, 17 başarılı, 0 başarısız, 0 atlanan.
- Test süresi 0,9 saniye; kullanıcı toplam işlem süresini yaklaşık 3,2 saniye olarak bildirdi.
- Mac üzerindeki otomatik test ve LG V20 üzerindeki izole cihaz doğrulaması tamamlandı. Test harness'i gerçek `SqliteDatabaseBackup.cs` dosyasını kullandı; backup oluşturma, bütünlük kontrolü, yeni dizine restore ve kayıt okuma başarılı oldu. Canlı `/opt/sentinel` kurulumu ve gerçek mesaj verisi kullanılmadı.
- **S1-02 tamamlandı.**


### S1-03 — Ortak içerik kataloğu ilk şema uygulaması — 2026-12-22

- Added `apps/api/ContentCatalog/ContentCatalogItem.cs` with typed records for catalog items, categories and tags.
- Added `apps/api/Persistence/SqliteContentCatalogStore.cs`. It creates normalized `ContentItems`, `ContentCategories`, `ContentTags` and `ContentItemTags` tables in the existing `sentinel.db`, with indexes, foreign keys and basic metadata constraints.
- API startup initializes the catalog schema after the existing message store. Existing Messages and Devices tables are not altered.
- Added `docs/CONTENT-CATALOG.md` describing field semantics, indexes, relationships and deliberate scope boundaries.
- Added `tests/Sentinel.Api.Tests/SqliteContentCatalogStoreTests.cs` for table/index creation, coexistence with messaging schema, idempotency, constraints and category/tag relationships.
- No public catalog API, file upload, storage path or binary file handling was added. These remain S1-04/S1-05 work and security-gated.
- **Verification pending:** user must run `dotnet test Sentinel.sln -c Release` on MacBook Air M4 and report the complete result. If successful, deploy to LG V20 only after review and verify startup against the existing database; preserve all existing message/device records.


### S1-04 — Dosya depolama altyapısı ilk uygulama — 2026-12-24

- Added `IContentFileStorage` and `FileSystemContentStorage` with opaque GUID storage keys; user-controlled paths/filenames are not accepted.
- Writes and reads stream with a fixed 64 KiB buffer. Save computes byte length and SHA-256 incrementally, writes to a same-directory temporary file, then moves it into place; cancellation/failure attempts to remove the temporary file.
- Added safe open/delete operations that resolve only validated GUID keys.
- Added `SENTINEL_CONTENT_DIR`; default is `<SENTINEL_DATA_DIR>/content`. The storage root is not created at API startup, so unavailable optional removable storage does not prevent messaging/API startup. File operations report an unavailable root rather than silently falling back.
- Added nullable `ContentItems.StorageKey` and a unique partial index. Startup performs an additive migration for existing databases, preserving existing content rows and unrelated Messages/Devices tables.
- Added `docs/CONTENT-STORAGE.md` and updated `docs/CONTENT-CATALOG.md`.
- Automated tests cover streaming round-trip/hash/length, key validation, deletion, cancellation cleanup, unavailable roots, configuration and additive schema migration.
- **GitHub Actions CI passed:** run #31 on 2026-12-24; Release build and 28/28 tests passed, 0 failed/skipped. Dependency vulnerability scan reported no vulnerable packages. An initial test assertion queried the wrong PRAGMA result column; the test was corrected and the subsequent full run passed.
- **MacBook Air M4 doğrulaması başarılı:** Kullanıcı testlerin başarılı olduğunu bildirdi. Ayrıntılı test sayısı/çıktısı paylaşılmadığından sayı kaydedilmedi.
- **LG V20 güncelleme öncesi salt-okunur baseline (2026-12-24):** `/root/.local/share/SENTINEL/sentinel.db`; `PRAGMA integrity_check=ok`, `Messages=35`, `Devices=2`, `ContentItems=0`; `ContentItems.StorageKey` henüz yok. Bu değerler güncelleme sonrası veri koruma ve eklemeli migration kontrolü için referanstır. DB kontrolü read-only modda yapıldı.
- **LG V20 güncelleme ve migration doğrulaması başarılı (2026-12-24):** Güncelleme sonrası `/health` status=ok, SQLite `integrity_check=ok`, `Messages=35` (güncelleme öncesi 35; korundu), `Devices=3` (güncelleme öncesi 2; yeni cihaz kaydı olasılığı var, henüz açıklanmadı), `ContentItems=0`, `ContentItems.StorageKey` mevcut ve `IX_ContentItems_StorageKey` mevcut. Veritabanı salt-okunur kontrol edildi.
- **iPhone mesajlaşma regresyonu başarılı (2026-12-24):** Kullanıcı son LG V20 güncellemesinden sonra istemci üzerinden mesajlaşmanın çalıştığını doğruladı.
- **S1-04 tamamlandı:** MacBook Air M4 testleri, CI (28/28), LG V20 deployment/startup, SQLite bütünlüğü, 35 mevcut mesajın korunması, `StorageKey` sütunu ve unique index migration doğrulandı. Mesajlaşma regresyonu da başarılı.
- **Kalan ayrı doğrulama:** Gerçek microSD mount yolunun Android/Termux/PRoot içinden erişilebilirliği henüz test edilmedi. Bu, S1-04 dosya depolama servisinin tamamlanmasını engellemez; kart entegrasyonu için ayrıca doğrulanacaktır. No public content upload/download/delete endpoints were added.

### S1-03 — Mac ve LG V20 doğrulamaları başarılı — 2026-12-24

- Kullanıcı yeni içerik kataloğu kodunu MacBook Air M4'e çekip `dotnet test Sentinel.sln -c Release` çalıştırdı ve testlerin başarılı olduğunu bildirdi. Ayrıntılı test sayısı paylaşılmadı.
- LG V20'de güncelleme sonrası `/health` endpoint'i HTTP 200 OK döndürdü; API 8080 portunda çalışıyor.
- Mevcut kalıcı veritabanı `/root/.local/share/SENTINEL/sentinel.db` olarak doğrulandı.
- SQLite `PRAGMA integrity_check` sonucu `ok`.
- Mevcut kayıtlar korundu: `Messages=28`, `Devices=2`.
- İçerik kataloğu şeması başarıyla oluşturuldu: `ContentCategories`, `ContentItems`, `ContentTags`, `ContentItemTags`; toplam tablolar ayrıca mevcut `Messages` ve `Devices` tablolarını içeriyor. `ContentItems=0` beklenen başlangıç durumudur.
- PRoot komutunda bir assertion uyarısı ilk denemede görülse de sonraki komutta veritabanı sorguları tamamlandı ve bütünlük kontrolü başarılı oldu.
- **S1-03 Mac testleri, LG V20 şema/DB bütünlüğü ve mesajlaşma regresyon doğrulaması tamamlandı.** Kullanıcı güncelleme sonrası mevcut mesajlaşmanın çalıştığını ayrıca doğruladı.

## Sprint 2 — İlk bilgi ürünleri (P2)

- [x] **S2-01 — Acil Durum rehber kataloğu için güvenli yayın kapısı ve salt-okunur API.** İçerik kayıtlarına `PublicationStatus` (varsayılan `draft`) ve `ReviewedAtUtc` eklendi. Yalnızca `guide` türünde, `published` durumunda ve inceleme tarihi olan kayıtlar `/api/emergency/guides`, `/categories` ve `/{id}` üzerinden görünür. Mevcut kayıtlar otomatik yayımlanmaz. Kaynak/lisans metadatası API yanıtında taşınır. Dosya akışı ve güvenli içerik editör/yayınlama aracı henüz yok.
- [x] **S2-02 — İlk Acil Durum içerik paketi.** İlk 9 rehberden kapsamlı 24 Türkçe çevrimdışı hayatta kalma/afet rehberine genişletildi. Deprem, yangın, sel, fırtına, yıldırım, heyelan, çığ, CPR/AED, kalp krizi/inme, boğulma, zehirlenme, karbonmonoksit, hipotermi, sıcak çarpması, elektrik kazası, su/gıda güvenliği, tahliye, barınma, iletişim ve psikolojik ilk yardım kapsanıyor. İçerikler klinik uzman onayı değildir; uygulamalı eğitim ve profesyonel yardımın yerine geçmez. Kullanıcı arayüzünde kaynak URL'leri gösterilmez. Veri: `apps/api/wwwroot/data/emergency-guides.json`; editoryal sınırlar: `docs/EMERGENCY-GUIDES.md`.
- [x] **S2-03 — Acil Durum modül arayüzü.** Ana sayfadan erişim; kategori, yerel arama ve rehber detayları. İçerikler aynı origin altındaki statik JSON paketinden okunur; internet gerekmez. Mobil arayüz iyileştirildi. `apps/api/wwwroot/emergency.html`.
- [x] **S2-06 — Web sayfaları mobil düzenlemesi (kod incelemesi).** Ana sayfa, mesajlaşma ve Acil Durum sayfası responsive CSS ve dar ekran düzenleriyle güncellendi. Mesajlaşmada dar sol sütun yerine yatay kaydırılabilir sohbet seçici ve tam genişlikli sohbet alanı kullanılır. Gerçek iPhone/Android cihazlarda görsel kabul testi hâlâ yapılmalı.
- [ ] **S2-04 — İçerik dosyası okuma/akış uçları.** ETag ve byte-range ile güvenli PDF/video akışı; dosya bütünlüğü ve eksik depolama davranışları.
- [ ] **S2-05 — Bilgi Merkezi ve Kütüphane.** ZIM/Kiwix arşiv araştırması, PDF/e-kitap kataloglama ve yerel okuyucu.


### 2026-12-24 — Mobil arayüz ve Acil Durum ansiklopedisi genişletmesi

- Acil Durum JSON paketi 9'dan 24 rehbere genişletildi; yeni başlıklar arasında kalp krizi/inme, kalp durması ve CPR/AED, hava yolu tıkanması, zehirlenme, karbonmonoksit, hipotermi, sıcak çarpması, elektrik kazası, yıldırım/fırtına, heyelan, çığ, kaybolma, tahliye/barınma, psikolojik ilk yardım ve iletişim/pil yönetimi var.
- Genel ilk yardım rehberinin başlığından 112 ifadesi çıkarıldı; 112 yalnızca acil yardım çağrısı bağlamında geçer, başlı başına bir ansiklopedi konusu değildir.
- Arayüzde dış kaynak URL'leri kaldırıldı. İçerik, internet olmadan aynı yerel statik JSON paketinden okunur.
- Ana sayfada dar ekran kartları, başlık ve durum alanları; Acil Durum sayfasında kategori/arama/rehber okuma; mesajlaşmada mobil yatay sohbet seçici ve dikey tam genişlikli sohbet düzeni iyileştirildi.
- Bu değişiklikler kaynak kod/CSS incelemesiyle yapıldı. Gerçek iPhone Safari ve Android cihaz üzerinde görsel ve dokunma kabul testi henüz yapılmadı; bu yüzden “tüm telefonlarda sorunsuz” sonucu henüz iddia edilmiyor.
- Tıbbi/ilk yardım içerikleri klinik uzman incelemesinden geçmiş protokol değildir. Uzman incelemesi, içerik sürüm/hash kontrolü ve mobil cihaz kabul testi açık işlerdir.


### 2026-12-24 — Acil Durum saha rehberi derinleştirmesi

- Acil Durum paketi 24'ten 25 rehbere çıkarıldı; suda boğulma, yiyecek/yabancı cisimle hava yolu tıkanmasından ayrı rehber olarak eklendi.
- İlk yardım/ABCDE, kanama-kırık-yanık, yetişkin CPR/AED, hava yolu tıkanması ve zehirlenme rehberleri kısa not olmaktan çıkarılıp senaryo temelli adım adım saha akışlarına dönüştürüldü.
- Kritik rehberlerde "ŞİMDİ OLUYORSA", ilk eylem, tanıma, adım adım müdahale, yapılmaması gerekenler, özel durumlar ve yardım gelene kadar izlem bölümleri kullanıldı.
- Güncel ilk yardım içeriği ERC 2025 First Aid ve Adult BLS kılavuzları; yerel eğitim kapsamı MEB ve Türk Kızılay ilk yardım materyalleri temel alınarak düzenlendi.
- **Uzman incelemesi bekliyor:** Bu içerikler klinik/afet uzmanı onayından geçmiş protokol değildir. Yaygınlaştırma öncesi yetkin ilk yardım eğitmeni ve ilgili sağlık uzmanlarınca gözden geçirilmelidir.
- Kalan 19 rehberin de aynı ayrıntı seviyesine getirilmesi, resimli adım kartları ve gerçek telefon testleri açık iştir.


### 2026-12-24 — Kiwix arşivi için kalıcı yerel veri dizini

- Mac geliştirme checkout'u ve LG V20 çalışma alanı için ortak arşiv yolu standartlaştırıldı: `data/kiwix/wikipedia_tr_all_maxi_2026-09.zim`.
- `data/` Git tarafından tamamen yok sayılır; 8.3 GB ZIM arşivi GitHub'a yüklenmez.
- Root `.gitignore` yerel runtime verisinin Git dışında kalacağını açıkça belirtir.
- Root README'ye Mac ve LG V20 için aynı göreli veri düzeni ve kalıcılık kuralı eklendi.
- `install-termux.sh` yeniden kurulum sırasında `/opt/sentinel/data` ve mevcut `/opt/sentinel/library` dizinlerini silmeyecek şekilde düzeltildi.
- Mevcut `update-web.sh` dağıtımı yalnızca `src`, `wwwroot` ve `bin/Release/net10.0` yollarını değiştirir; `/opt/sentinel/data` ve `/opt/sentinel/library` alanlarına dokunmaz. Uçtan uca yeni güncelleme testi henüz yapılmadı.
- Kullanıcıdan beklenen cihaz işlemi: Mac'te arşivi `~/Projects/Sentinel/data/kiwix/` altına; LG V20'de mevcut `/opt/sentinel/library/kiwix/` arşivini `/opt/sentinel/data/kiwix/` altına taşımak. Taşıma öncesi/sonrası dosya bütünlüğü hash ile doğrulanmalı.
- İlgili GitHub değişiklikleri: installer commit `4d41d11`, README commit `e061b9c`, `.gitignore` son commit `9b94f99` (sonraki eşzamanlı commit'lerle ana dalda birleşmiş durumdadır).


### 2026-12-24 — Kiwix yerel sunucu ve Bilgi Merkezi bağlantısı

- MacBook Air M4 üzerinde Kiwix Tools 4.0.0 çalıştırıldı; Türkçe Wikipedia ZIM arşivi 8081 portunda yayınlandı. Kullanıcı arama sonuçlarını ve makale sayfasını tarayıcıda doğruladı.
- LG V20 / Debian 13.8 / ARM64 üzerinde Kiwix Server kuruldu; aynı 8.3 GB ZIM arşivi `/opt/sentinel/data/kiwix/` altından 8081 portunda yayınlandı.
- Kullanıcı iPhone'dan LG V20 hotspot adresi `http://192.168.43.1:8081` üzerinden Kiwix arayüzünün açıldığını doğruladı.
- Ana sayfadaki Bilgi Merkezi kartı artık aynı cihazdaki Kiwix sunucusuna dinamik olarak `http(s)://<SENTINEL-host>:8081/` bağlantısı verir; yeni sekmede açılır. Böylece LAN IP adresi sabitlenmez ve Mac/LG V20 aynı arayüz kodunu kullanır.
- UI değişikliği: `apps/api/wwwroot/index.html`, commit `25b9ea8`.
- **Bekleyen doğrulama:** Kullanıcı GitHub'dan güncel kodu Mac'e çekip update-web.sh ile LG V20'ye dağıttıktan sonra ana sayfadaki Bilgi Merkezi kartına basarak yönlendirmeyi test etmeli. Mac ve LG V20 Kiwix süreçlerinin yeniden başlatma sonrası otomatik açılması henüz yapılandırılmadı; şu an elle başlatılıyorlar.
- **Henüz yapılmadı:** Tam internet kesintisi testi, Kiwix servislerinin kalıcı/arka plan servisleri olarak yönetimi ve Kiwix durum sağlık göstergesi.


### 2026-12-25 — SENTINEL/Kiwix ortak servis yaşam döngüsü

- `fix-launcher.sh`, `sentinel start` çağrısında Kiwix'i de başlatacak şekilde güncellendi. Kiwix arşivi: `/opt/sentinel/data/kiwix/wikipedia_tr_all_maxi_2026-09.zim`; ikili dosya `/opt/kiwix-tools` altında aranır; HTTP portu 8081.
- `sentinel status` artık SENTINEL (8080) ve Kiwix (8081) durumlarını ayrı raporlar.
- `sentinel stop` önce Kiwix'i, ardından SENTINEL API sürecini durdurmayı dener. Kiwix başlatılamazsa SENTINEL yine de çalışır; Kiwix logu Termux'ta `~/.sentinel-kiwix.log` dosyasına yazılır.
- GitHub commitleri: `2dbf5d3` ve `256e9a9`.
- **Henüz LG V20 üzerinde doğrulanmadı.** Kullanıcı internetsiz olduğu için güncel `fix-launcher.sh` dosyasını telefona aktarma adımı bekliyor. Aktarım sonrası start/status/stop ve iPhone LAN erişimi test edilmeli.
- `install-termux.sh` içindeki gömülü eski başlatıcı henüz bu Kiwix entegrasyonuna eşitlenmedi. Temiz kurulum öncesi ayrıca güncellenmeli.


### 2026-12-25 — SENTINEL içinde yerel Wikipedia okuyucu (ilk uygulama)

- Ana sayfadaki Bilgi Merkezi kartı artık `/wiki.html` yerel okuyucu ekranına gider; Kiwix'in kendi ana sayfasını yeni sekmede açmaz.
- `GET /api/wiki/search?q=...` Kiwix'in XML tam metin aramasını SENTINEL aynı-origin API üzerinden iletir.
- `GET /api/wiki/article?path=...` seçilen ZIM makale içeriğini Kiwix `/raw` uç noktasından alır. Makale görüntülemesi iframe sandbox içinde yapılır; script/form/iframe/object/embed öğeleri çıkarılır.
- Yeni dosya: `apps/api/wwwroot/wiki.html`. API: `apps/api/Program.cs`. Ana sayfa: `apps/api/wwwroot/index.html`.
- İlgili commitler: API `e1904c7`, article response düzeltmesi `ef738dc`, okuyucu `0bd2423`, ana sayfa `b782496`.
- **Test bekliyor:** Mac üzerinde Release build ve gerçek Kiwix arşiviyle XML yanıt biçimi/makale URL'si doğrulanmalı; ardından LG V20'ye dağıtılıp arama, makale açma, geri dönme ve internet kapalı LAN testi yapılmalı. Kiwix kapalıyken API'nin 503 vermesi beklenir.
- Not: Kiwix'in `/search` XML yapısı ve ZIM link biçimi farklı arşiv/kiwix sürümlerinde gerçek cihazda doğrulanmadan tamamlanmış kabul edilmemeli. Kiwix'in resmî API dokümanı: `/search` XML ve `/raw/ZIMNAME/content/PATH`.

### 2026-12-25 — Wikipedia makale içi medya proxy'si (ilk uygulama)

- Kiwix ham içerik uç noktasından görsel/medya kaynaklarını SENTINEL aynı-origin API üzerinden sunmak için `GET /api/wiki/resource?path=...` eklendi.
- Kaynak yolu doğrulaması, 20 MiB yanıt sınırı ve upstream içerik türünün korunması eklendi.
- Wikipedia okuyucusunda makale içindeki `img[src]`, `source[src]`, `video[poster]` ve `srcset` yolları yerel SENTINEL proxy'sine dönüştürülüyor.
- **Mac üzerinde kullanıcı doğrulaması başarılı (2026-12-25):** Kullanıcı güncel kodu çekip derledikten sonra Wikipedia makale görsellerinin SENTINEL okuyucusunda yüklendiğini doğruladı.
- **Kalan doğrulama:** LG V20 üzerinde, internet bağlantısı kapalıyken görsellerin yüklenmesi; ayrıca özel Kiwix medya yolları ve CSS arka plan görsellerinin kapsamı kontrol edilmeli.

### 2026-12-25 — Android Wikipedia makale içi bağlantı sorunu ve çözüm adayı

- LG V20 testinde arama sonucu ve ilk makale açılıyor; makale içi bağlantıya dokununca okuyucunun arama ekranına döndüğü bildirildi.
- İlk deneme: iframe içindeki her bağlantıya doğrudan `onclick` handler bağlandı (commit `6390fdb`); kullanıcı LG V20'de sorunun devam ettiğini doğruladı. Bu yaklaşım sorunu çözmedi.
- **Yeni uygulama (commit `30d51f2`):** Makale içeriği artık sandbox'lı `srcdoc` iframe içine değil, okuyucu sayfasının kendi DOM'una yerleştiriliyor. Böylece Android'in iframe/srcdoc navigasyon ve olay yakalama farklılıkları devreden çıkarılıyor. İçerik eklenmeden önce script/form/iframe/object/embed öğeleri ve tüm inline `on*` olay nitelikleri temizleniyor. Makale bağlantıları ana belge üzerinde yakalanıp `openArticle` ile SENTINEL okuyucusunda açılıyor; iç bağlantı yolları yine yerel API üzerinden yükleniyor.
- Bu değişiklik kaynak kod seviyesinde uygulandı; **LG V20 cihaz kabul testi henüz yapılmadı.**
- **Kullanıcı testi:** Mac'te `git pull`, Release build ve `update-web.sh` dağıtımı; ardından Ali Candaş → Türkiye bağlantısı ve en az iki ardışık iç bağlantı geçişi. Arama sonuçlarına dönme düğmesi ve görseller de regresyon testine dahil edilmeli.


## Emergency module — 2026-12-26 update

- Emergency guide package contains 38 Turkish guides in `apps/api/wwwroot/data/emergency-guides.json`; the Mac Release test run passed 36/36 tests after the user pulled commit `c8fe5bf`.
- User confirmed the guide list renders and a search for “yanık” returns 9 relevant guides. The screenshot shows readable result cards and source metadata.
- The dashboard `index.html` already links its Acil Durum tile directly to `/emergency.html`.
- The emergency page reads the JSON package from the same SENTINEL origin, so internet access is not required while the client remains connected to the local SENTINEL network.
- Detail UI displays source/review status and package update metadata; 112 emergency notice is present.
- Added CI tests for dashboard-to-emergency navigation, 112 notice, guide package coverage/categories, JSON structure and legacy Android WebView search compatibility.
- Updated `docs/EMERGENCY-GUIDES.md` to close the initial 38-guide content scope and state the remaining release gates.
- All content remains an editorial draft. P0/P1 specialist review is outstanding; never describe the guides as expert-approved.
- Remaining acceptance: user to verify one guide detail opens, category filtering/back navigation work, then repeat core checks on iPhone Safari and LG V20 Android WebView with internet disabled but local Wi-Fi connected.
- Do not deploy to LG V20 as part of this content-only pass; preserve the live SQLite database.

### 2026-12-28 — Türkiye çevrimdışı harita görüntüleyicisi

- Türkiye Shortbread MBTiles arşivi Mac ve LG V20'ye indirildi; Git deposuna eklenmez.
- API: `GET /api/maps/status` arşiv metadata/zoom/karo sayısını doğrular; `GET /api/maps/tiles/{z}/{x}/{y}.pbf` aynı-origin vektör karo sunar ve XYZ→TMS dönüşümü yapar.
- MapLibre GL JS 5.6.2, Open Sans Semibold glyph dosyaları ve Shortbread MapLibre stili yerel varlıklardan yüklenir; normal çalışma sırasında CDN/harici tile/font isteği yoktur.
- `/maps.html` Türkiye görünümü, durum/istatistik, yakınlaştırma, pusula ve ölçek kontrollerini sağlar.
- `scripts/install-map-assets.sh` yayınlama sırasında MapLibre JS/CSS ve gerekli glyph aralıklarını yerel web köküne kurar. Bu indirme sadece kurulum/güncelleme aşamasındadır.
- Harita arşivi yolu, mesaj veritabanının `LocalApplicationData/SENTINEL` konumundan ayrıştırıldı: `SENTINEL_MAPS_DIR` açıkça verilebilir; aksi halde uygulama önce uygulama veri dizinindeki `maps`, sonra uygulama kökünden yukarı doğru `data/maps` arşivini arar. Böylece mevcut SQLite DB taşınmaz.
- `OfflineMapViewerTests` ile yerel tile/glyph kaynakları, sayfanın CDN kullanmaması, varlık kurucusu ve harita dosyası yol çözümlemesi test kapsamına alındı.
- **URL düzeltmesi (2026-12-28):** Kullanıcının Mac ekranında arşiv doğrulanmasına rağmen MapLibre `Failed to parse URL from /api/maps/tiles/...` hatası verdi. `maps.html` artık yerel stili önce fetch edip tile, glyph ve varsa sprite URL'lerini `new URL(..., window.location.href)` ile mutlak aynı-origin URL'ye çeviriyor. Bu regresyon için `OfflineMapViewerTests` genişletildi.
- **Cihaz kabul testi bekliyor:** URL düzeltmesinden sonra Mac Release build + harita görsel testi; ardından LG V20 dağıtımı ve iPhone hotspot üzerinde internet kapalıyken pan/zoom/etiket testi. Mevcut DB, mesajlar, içerik ve ZIM verileri korunmalı.
