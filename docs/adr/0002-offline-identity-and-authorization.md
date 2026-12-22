# ADR 0002 — Offline enrollment, authentication and authorization

- Status: Accepted design; implementation pending
- Date: 2026-12-22
- Scope: first single-node, offline-capable pilot on a trusted local network

## Context

The current message API accepts caller-supplied `SenderId` and `RecipientId` values. These UUIDs are labels, not proof of identity. Any client that can reach the HTTP API can currently submit messages as another sender and query messages for an arbitrary recipient. A shared Wi-Fi network is not a trust boundary.

Authentication must work without internet access, avoid dependence on a cloud identity provider, support explicit device revocation, and remain small enough for the LG V20 host.

## Decision

### 1. Transport security is deferred for the local-network prototype

- The first pilot is limited to a physically controlled, single SENTINEL hotspot coverage area. It currently uses HTTP on the local network.
- The local Wi-Fi password is not user authentication and does not prevent a connected participant from inspecting or spoofing unauthenticated API requests.
- Do not transmit real passwords, long-lived bearer tokens, or sensitive/private messages over the current HTTP prototype.
- Before implementing account credentials or private messaging, select and verify a transport-security approach that works for the actual iOS and Android client distribution model. Do not assume that installing a private CA on every client is an acceptable onboarding flow.
- HTTPS and private-CA bootstrap are deferred; the abandoned local-CA bootstrap is not part of the current deployment.

### 2. Offline enrollment is invitation-based

- The node operator creates a high-entropy, single-use enrollment invitation through a local administrative operation; no public self-service registration endpoint is provided.
- The invitation is stored only as a cryptographic hash, has a short expiry, and is consumed atomically on successful enrollment.
- Enrollment creates a user identity and the first device session. The invitation secret is never written to application logs or persisted in plaintext.
- The first administrator is provisioned locally by the operator; there is no hard-coded default admin account or password.

### 3. User and device identity are separate

- A user has a stable server-generated UUID and a display name.
- A device/session is separately identifiable and independently revocable.
- Once a suitable secure transport is selected and verified, initial sign-in may use a username plus password. Passwords must be stored only as salted, adaptive password hashes using a maintained framework implementation; never reversible encryption or plaintext.
- The server issues a cryptographically random, opaque bearer session token. Only a SHA-256 hash of the token is stored.
- Sessions have an explicit expiry and can be revoked. Token values are shown only once and are never logged.
- Password reset and account recovery are operator-mediated for the first offline pilot; no email/SMS dependency is introduced.

### 4. Authorization is enforced by the server

- The authenticated user identity is taken only from the validated session, never from request JSON.
- Message submission derives `SenderId` from the authenticated principal. A client cannot choose another sender.
- Message reads are scoped to the authenticated recipient. A caller cannot supply an arbitrary recipient ID to read another user's messages.
- Conversation membership is checked server-side before read/write. A UUID alone never grants access.
- Administrative operations require an explicit administrator role and are separate from ordinary user permissions.
- Revoked, expired, or unknown sessions are rejected consistently.

### 5. Security and operational requirements

- Apply rate limits to enrollment and login; use generic login failures to reduce account enumeration.
- Validate request sizes and input lengths; avoid logging passwords, invitation codes, session tokens, message bodies, or authorization headers.
- Use constant-time comparisons where comparing secret-derived values.
- Use database transactions for one-time invitation consumption and session changes.
- Add tests for expiry, replay, revocation, invalid credentials, sender spoofing, recipient isolation, and conversation membership.
- Back up the database and any future authentication/key material separately with documented recovery steps. Never commit private keys or secrets.
- Do not claim end-to-end encryption. Transport security and end-to-end encryption are separate concerns; the node can still read message content unless a separately reviewed E2EE protocol is implemented.

## Consequences

- The next implementation milestone is to select a practical client transport-security approach before introducing credentials or private messaging.
- After a suitable transport-security approach is verified, implement invitations, users, password hashing, opaque sessions and revocation.
- Then migrate message endpoints to authenticated identity and conversation-membership authorization.
- Existing test messages and caller-supplied UUID contracts are development fixtures; migration must not silently treat those IDs as authenticated users.
- This is a staged security design, not a certification. The first pilot still needs threat review, backup/restore testing and multi-device testing.

## Alternatives rejected

- **Trust the Wi-Fi password:** rejected; LAN membership does not identify a user and does not prevent spoofing.
- **Accept client-supplied sender/recipient UUIDs:** rejected; identifiers are not credentials.
- **Store bearer tokens in plaintext:** rejected; a database read would expose reusable sessions.
- **Use a cloud identity provider:** rejected for the first release because core enrollment and sign-in must work with no internet.
- **Invent a custom password or encryption algorithm:** rejected; use maintained platform cryptography and keep E2EE as a separately reviewed protocol.
