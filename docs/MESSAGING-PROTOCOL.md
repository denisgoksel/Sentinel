# SENTINEL Messaging — First Slice Contract

- Status: Single-node SQLite write/read and process-restart persistence verified on Mac and LG V20; backup/restore and security/client work pending
- Date: 2026-12-22
- Scope: single-node, text-only, local-LAN messaging foundation
- Explicitly out of scope: user authentication, multi-node federation, SignalR, attachments, end-to-end encryption, mesh routing

## 1. Design rules

1. A message is not accepted until its database transaction commits.
2. `accepted` means durable on this node; it does not mean delivered to a recipient.
3. Every client-generated message has a stable UUID. Repeating the same submission must not create a second message.
4. Message bodies must never appear in application logs.
5. All timestamps are UTC.
6. The first slice is a single-node local prototype. It must not be described as secure for real emergency/private communications until identity, authorization and encryption are implemented.

## 2. Minimal domain model

### Message

| Field | Type | Rule |
|---|---|---|
| Id | UUID | Client-generated stable identifier; primary key |
| ConversationId | UUID | Required conversation identifier |
| SenderId | UUID | Required sender identifier; temporary trusted identity is not yet implemented |
| RecipientId | UUID | Required recipient identifier |
| Body | string | UTF-8 text; trim only for validation, preserve submitted content |
| CreatedAtUtc | DateTimeOffset | Server-assigned UTC timestamp |
| AcceptedAtUtc | DateTimeOffset | Server-assigned UTC timestamp after durable acceptance |
| Status | enum | Initially `Accepted`; delivery states are added in a later slice |

The first implementation stores one direct message per recipient. Group conversations and attachments are deferred.

### Idempotency

- `Message.Id` is the idempotency key.
- First submission inserts the message and returns `201 Created`.
- A retry with the same ID and identical immutable payload returns the existing message with `200 OK`.
- Reuse of the same ID with a different sender, recipient, conversation or body returns `409 Conflict`.
- A database uniqueness constraint, not an in-memory check, enforces this rule.

## 3. Initial HTTP contract

### Submit a message

`POST /api/messages`

Request:

```json
{
  "id": "8b9f35e2-4a1a-4e0d-9a1b-0f4a5a7c1001",
  "conversationId": "6c8e9f10-1112-4131-8415-161718192021",
  "senderId": "1c2d3e4f-5051-4234-8567-8899aabbccdd",
  "recipientId": "9a8b7c6d-5e4f-4321-8765-43210fedcba9",
  "body": "Buradayım, güvendeyim."
}
```

Validation:
- IDs must be non-empty UUIDs.
- Body must contain non-whitespace text and be at most 4,000 UTF-8 characters.
- Reject malformed JSON and missing fields with `400 Bad Request`.
- Do not silently truncate content.

Responses:
- `201 Created`: new message committed.
- `200 OK`: exact duplicate retry; return the previously accepted message.
- `409 Conflict`: message ID already exists with a different payload.
- `413 Payload Too Large`: request exceeds configured request/body limit.
- `503 Service Unavailable`: persistence is unavailable; do not acknowledge acceptance.

Accepted response:

```json
{
  "id": "8b9f35e2-4a1a-4e0d-9a1b-0f4a5a7c1001",
  "status": "accepted",
  "createdAtUtc": "2026-12-22T08:00:00Z",
  "acceptedAtUtc": "2026-12-22T08:00:00Z"
}
```

### Read messages for a recipient

`GET /api/messages?recipientId={uuid}&after={optional-utc-timestamp}&limit={optional-int}`

- Default limit: 50; maximum: 100.
- Stable ordering: `AcceptedAtUtc ASC, Id ASC`.
- The endpoint returns only messages addressed to the requested recipient.
- This endpoint is a prototype contract only; authorization must be added before exposing private conversations to untrusted LAN clients.

## 4. Persistence and transaction boundary

Initial store: SQLite in the configured persistent data directory, not the build directory or temporary PRoot filesystem.

First schema:

```sql
CREATE TABLE Messages (
    Id TEXT NOT NULL PRIMARY KEY,
    ConversationId TEXT NOT NULL,
    SenderId TEXT NOT NULL,
    RecipientId TEXT NOT NULL,
    Body TEXT NOT NULL,
    CreatedAtUtc TEXT NOT NULL,
    AcceptedAtUtc TEXT NOT NULL,
    Status TEXT NOT NULL
);

CREATE INDEX IX_Messages_Recipient_AcceptedAt
    ON Messages (RecipientId, AcceptedAtUtc, Id);
```

The insert and any future delivery-queue record must be committed in one transaction. The API may return `accepted` only after commit succeeds. A later migration will add a durable delivery/outbox table before background delivery is implemented.

## 5. Current implementation status

Committed to `main` on 2026-12-22:
- `Microsoft.Data.Sqlite` 10.0.0 provider added to the API project.
- Startup creates the configured data directory and initializes `sentinel.db`, the `Messages` table and recipient index.
- `POST /api/messages` validates required UUIDs and a 1–4,000 Unicode-scalar body, persists before acknowledging, returns 201 for a new message, 200 for an identical retry, and 409 for a conflicting reuse of the ID.
- `GET /api/messages` reads a recipient's messages with optional ISO-8601 cursor and bounded page size.
- SQLite storage errors return 503; logs include only trace/error metadata, never message content.
- Automated store tests cover exact retry, conflicting payload and recipient filtering.

**Verified on MacBook Air M4 (2026-12-22):** NuGet restore and Release build succeed; `dotnet list Sentinel.sln package --vulnerable --include-transitive` reports no vulnerable packages; all 12 xUnit tests pass; a new POST returns 201; recipient GET returns the saved message; exact retry returns 200 without a duplicate; reuse of the same ID with a changed payload returns 409; after stopping and restarting the API with the same `SENTINEL_DATA_DIR`, GET still returns the original message.

**Verified on LG V20 (2026-12-22):** The deployed API passed its health check; a test message was submitted and read back through the recipient GET endpoint. After `sentinel stop` followed by `sentinel start`, the recipient GET returned HTTP 200 and the original message JSON. This verifies the phone's SQLite runtime and persistence across a normal API process restart. The phone test does not establish backup/restore, abrupt power-loss durability or long-term endurance.

**Not yet verified:** backup/restore, authenticated client-to-client messaging, delivery acknowledgements, SignalR and multi-node forwarding. This remains a controlled-development foundation, not a secure or production-ready messenger.

## 6. Implementation sequence

1. Add SQLite provider and migration mechanism.
2. Add validated message request/response contracts and domain entity.
3. Add persistence service with unique-ID/idempotency behavior.
4. Add submit and recipient-read endpoints.
5. Add unit/integration tests for validation, duplicate retry, conflicting retry, persistence failure and recipient filtering.
6. [x] Verify messages survive API process restart on Mac with the same persistent data directory.
7. [x] Repeat the persistence/restart test on LG V20; the original message was returned after `sentinel stop` / `sentinel start` on 2026-12-22.

## 7. Security gate

This first slice is for controlled development testing only. `SenderId` and `RecipientId` are identifiers, not proof of identity. The current HTTP endpoints are unauthenticated: do not expose them to untrusted LAN users or use them for private/sensitive communication. Before using this prototype with real users or private content, select and verify a transport-security approach suitable for ordinary iOS/Android clients, then implement invitation-based enrollment, authentication, per-device session expiry/revocation, server-side conversation authorization and rate limits. The current HTTP API is limited to controlled testing on the local hotspot and is not suitable for sensitive communication. See ADR 0002.

## 8. Human-friendly device directory and open inbox — implementation added 2026-12-22

The first UUID exchange was technically functional but not usable for people. The web client now keeps UUIDs internal and uses a short numeric device address.

### Device directory

- On first page load, each browser installation registers its persistent internal `DeviceId` with `POST /api/devices/register`.
- The node allocates a unique, eight-digit numeric `Code` and stores it in the existing SQLite database.
- Re-registering the same `DeviceId` preserves its code and updates its display name.
- `GET /api/devices/code/{code}` resolves a numeric code to the internal device identity.
- The code is a public address on this SENTINEL node, not a password, phone number, secret, or authentication factor. It is not globally portable between different SENTINEL nodes.
- Existing message UUIDs and the Messages table are retained; the Devices table is added with `CREATE TABLE IF NOT EXISTS`, so this is an additive startup schema change.

### Inbox and multiple conversations

- The client polls its own inbox and groups messages into separate one-to-one conversations.
- A sender does not need to be in the recipient's saved contacts before sending a message.
- Messages from an unknown sender still appear as a new conversation. The recipient can reply directly or save that sender to contacts afterward.
- Contacts are a local convenience list; they are not an allow-list and do not control who can message the device.
- This slice supports multiple separate one-to-one conversations. Group conversations are not implemented yet.

### Current validation status

- Added store tests for stable eight-digit code allocation, code lookup, display-name update and sender metadata on incoming messages.
- These changes are committed but still require `dotnet test Sentinel.sln -c Release`, deployment to the LG V20, and two-device verification.
- The existing HTTP prototype remains unauthenticated. Numeric codes are intentionally easy to share and must never be treated as identity proof. Rate limiting, spam controls, authenticated ownership, and secure transport remain required before untrusted/public use.
