# SENTINEL Threat Model (Initial)

## Scope

This is an initial threat-model checklist for a local-first emergency communication system. It is not a security certification or a claim that the current scaffold is production-ready.

## Assets to protect

- Message content, attachments, and metadata.
- User identities, credentials, and session tokens.
- Conversation and incident membership.
- Node identity and cryptographic keys.
- Delivery queues, audit records, and backups.
- Availability of local communication during an incident.

## Trust boundaries

1. User device to local SENTINEL node.
2. SENTINEL node to another node (future federation).
3. Operator workstation to administration interface.
4. Application process to database and filesystem.
5. Backup media and restored installations.

A shared Wi-Fi or LAN is an untrusted transport. Physical access to an unattended node must also be considered. The current HTTP message endpoints are unauthenticated and must be treated as development-only.

## Threats and mitigations

| Threat | Initial mitigation |
|---|---|
| Unauthorized LAN user joins | Restrict the prototype to a controlled local hotspot; later add authenticated enrollment and authorization |
| Credential or session interception | No credentials or sensitive content in the current HTTP prototype; choose a usable transport-security model before adding them |
| Stolen device/session | Per-device opaque sessions, hashed token storage, expiry and operator/user revocation |
| Sender spoofing or recipient enumeration | Derive sender from authenticated principal; authorize recipient and conversation membership server-side |
| Stolen or guessed credentials | Strong password hashing, throttling, session revocation |
| Privilege escalation | Server-side authorization on every protected operation |
| Message tampering in transit | A future verified secure transport; current HTTP prototype is not suitable for sensitive content |
| Duplicate or replayed submissions | Stable message IDs, idempotency, timestamps and replay policy |
| Lost connectivity | Durable queues, local outbox, retry and clear status |
| Malicious or compromised peer | Explicit node trust, scoped credentials, revocation |
| Database or device theft | Disk encryption guidance, protected backups, key separation |
| Denial of service | Payload limits, quotas, bounded queues, resource monitoring |
| Sensitive data in logs | Structured redacted logs; never log message bodies or secrets |

## Security requirements before pilot

- Select and verify a practical transport-security approach for ordinary iOS/Android clients before adding credentials or private messaging.
- Define the account creation and recovery process for offline conditions.
- Implement invitation expiry/one-time consumption, password hashing, session expiry and revocation.
- Define user enrollment, trust, revocation, and key rotation for the single-node pilot.
- Decide whether end-to-end encryption is mandatory.
- Specify attachment scanning, size limits, and storage quotas.
- Define retention, deletion, and backup encryption policies.
- Perform dependency scanning, threat review, and penetration testing.
- Test behavior after power loss, disk full, clock drift, and database corruption.

## Incident response

Operators need a documented way to isolate a compromised node, revoke its credentials, preserve relevant audit logs, restore from a known-good backup, and re-enroll trusted clients.

## Non-goals

The initial version does not claim protection against a fully compromised endpoint, coercion of a user, or sophisticated radio/network-layer attacks. These require separate controls and operational procedures.
