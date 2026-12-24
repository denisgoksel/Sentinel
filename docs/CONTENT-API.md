# SENTINEL Content API — Contract (S1-05)

## Status

This document defines the first read-only public content API contract. It is a design contract, not a claim that these routes are already implemented. The general content API remains planned. The first read-only emergency-guide endpoints are implemented.

Content write, replacement and deletion operations remain disabled over the network until the invitation-based identity, authentication and authorization design is implemented and verified. Do not expose anonymous upload or delete endpoints.

## Principles

- The shared catalog stores metadata in SQLite; binary files are read through `IContentFileStorage` using opaque storage keys.
- Publicly served items must be deliberately curated for local-network distribution. Private messages, credentials and other sensitive records are never catalog content.
- Every list response is bounded and deterministic. The server must cap page size even if the client asks for more.
- User-supplied search text is data, never SQL syntax. Queries must use parameters.
- Missing metadata and missing physical files are distinct conditions.
- All timestamps are UTC ISO-8601 strings.
- File responses stream from storage; do not buffer a whole video, PDF or archive in RAM.
- Responses must not reveal filesystem paths or storage keys.

## Implemented emergency-guide read endpoints

- `GET /api/emergency/guides?q=&limit=` — returns at most 50 published, reviewed `guide` records. Search matches title, description and category name.
- `GET /api/emergency/guides/categories` — categories represented by published, reviewed guides.
- `GET /api/emergency/guides/{id}` — one published, reviewed guide by UUID.

A guide is public only when `PublicationStatus = 'published'` **and** `ReviewedAtUtc` is non-null. Existing and newly inserted records default to `draft`. Public responses omit storage keys and filesystem paths. The endpoints currently expose metadata only; guide file streaming is not yet implemented.

## General content read endpoints (planned)

### `GET /api/content`

List published/available catalog items.

Query parameters:

| Parameter | Meaning | Rule |
|---|---|---|
| `q` | Search title and description | Optional, trimmed, max 120 characters |
| `type` | Content type, e.g. `guide`, `document`, `video`, `article` | Optional, max 40 characters |
| `categoryId` | Category UUID | Optional |
| `tag` | Exact tag name | Optional, max 60 characters |
| `limit` | Page size | Default 20; server maximum 50 |
| `before` | Cursor for the next page | Opaque cursor; do not use client-provided SQL fragments |

Sort order is `AddedAtUtc DESC, Id ASC`. The response contains `items`, `nextCursor` and `hasMore`. Each item includes only public metadata: `id`, `contentType`, `title`, `description`, `category`, `tags`, `fileSizeBytes`, `mimeType`, `sourceName`, `sourceUri`, `licenseCode`, `licenseUri`, `contentVersion`, `createdAtUtc` and `addedAtUtc`. It never includes `storageKey` or a local path.

### `GET /api/content/{id}`

Return one item's public metadata. Return 404 when the ID does not exist. A catalog item without a file may still be returned as metadata-only content.

### `GET /api/content/categories`

Return categories ordered by name (case-insensitive), with an item count for each category. Categories with zero items may be included.

### `GET /api/content/{id}/file`

Stream the item's binary payload when one exists.

- Return 404 if the item or its payload is missing.
- Return 409 if the item is metadata-only and has no file.
- Set `Content-Type` from validated catalog MIME metadata, otherwise `application/octet-stream`.
- Set a safe `Content-Disposition: inline` filename derived from the title and a strong `ETag` based on SHA-256.
- Support a single HTTP byte range for resumable PDF/video/archive reads; return 416 for an invalid range.
- Never accept a storage key or filesystem path from the caller.

## Write endpoints (not enabled)

The following operations are intentionally unavailable until authenticated operator permissions exist:

- Create or edit content metadata.
- Upload or replace a content file.
- Delete content or categories.
- Create, rename or delete categories and tags.

When implemented, writes must validate metadata, stream uploads with a strict configured size limit, calculate SHA-256 server-side, write the blob first, commit metadata transactionally, and clean up an unreferenced blob if the metadata transaction fails. Deletion must verify authorization and remove catalog references safely; no operation may delete the live SQLite database or unrelated files.

## Error response shape

Use the ASP.NET Core Problem Details shape with stable machine-readable `title` or `extensions.code` values. Do not return exception messages, stack traces, storage paths or SQL details to clients.

Expected statuses:

| Status | Meaning |
|---|---|
| 200 | Successful list, detail, category or file response |
| 400 | Invalid query parameter or UUID |
| 404 | Item/category/file not found |
| 409 | Metadata-only item requested as a file |
| 416 | Invalid or unsatisfiable byte range |
| 503 | Catalog or configured storage is temporarily unavailable |

## Acceptance checklist for implementation

- [x] Emergency-guide read routes return only reviewed, published public metadata.
- [ ] Search, type, category and tag filters compose safely.
- [ ] Pagination is bounded and stable under equal timestamps.
- [ ] File reads stream and support byte ranges without loading the full file into memory.
- [ ] Missing file, metadata-only item and unavailable storage produce distinct safe responses.
- [ ] No write endpoint is reachable anonymously.
- [ ] Tests cover invalid IDs, limits, filters, pagination, ETag, range requests and storage failures.
- [ ] Existing messaging routes and records remain unchanged.
