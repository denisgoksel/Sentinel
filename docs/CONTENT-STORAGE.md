# SENTINEL Content File Storage — S1-04

## Purpose

Store binary payloads (PDFs, videos, offline map packages, ZIM archives and shared files) on the filesystem, not inside SQLite. SQLite keeps the catalog metadata and an opaque storage key.

## Configuration

- `SENTINEL_DATA_DIR`: existing application data directory; the SQLite database remains `sentinel.db` here.
- `SENTINEL_CONTENT_DIR`: optional content-file root.
- If `SENTINEL_CONTENT_DIR` is not set, the default is `<SENTINEL_DATA_DIR>/content`.
- Absolute paths are accepted. Relative configured paths are resolved against the application content root.

For an SD card, configure `SENTINEL_CONTENT_DIR` to the actual mounted directory visible inside the Debian/PRoot environment. On the unrooted LG V20, Android storage permission and PRoot path visibility must be verified separately. SENTINEL does not mount, format, or manage the card. Do not assume a directory path is an SD-card mount merely because the directory exists.

The storage service does not create the root during API startup. This allows the API and messaging to start even if optional removable storage is unavailable. A file operation fails with `ContentStorageUnavailableException` when the configured root is unavailable; there is no silent fallback to internal storage.

## File layout and safety

- Each payload is stored as a generated GUID key with a `.blob` extension.
- The key is opaque and is not a user-supplied filename or path.
- Only canonical GUID keys are accepted when opening or deleting files; path traversal strings are rejected.
- A write streams through a fixed 64 KiB buffer while computing SHA-256 and byte length. The entire file is never buffered in memory.
- Writes first go to a temporary file in the same directory. After the stream is flushed and closed, the temporary file is renamed to its final key. Incomplete/cancelled writes are cleaned up where possible.
- A generated key is never intentionally overwritten.
- Reads use asynchronous sequential file streaming.
- Delete accepts only a storage key and removes only the corresponding generated payload.

The storage service returns `StoredContentFile` containing `StorageKey`, `LengthBytes` and lowercase `Sha256`. `ContentItems.StorageKey` is nullable for metadata-only items and uniquely indexed when present.

## Boundaries and security

- The storage abstraction is registered in dependency injection but has no public HTTP upload, download, or delete endpoint in S1-04.
- Do not expose filesystem paths or storage keys as authorization tokens.
- Current messaging endpoints are still unauthenticated development endpoints. Content upload/delete endpoints must remain closed until authentication, authorization, quotas and abuse controls are designed.
- The storage layer does not decide MIME type or trust a client-provided filename. Those belong to a future validated import/API workflow.
- No automatic orphan cleanup is performed. A future catalog service must coordinate file deletion with metadata updates and define recovery for interrupted metadata/file operations.

## Verification

Automated tests cover streamed write/read, size and SHA-256, opaque key validation, deletion, cancellation cleanup, unavailable storage roots, configuration defaults/overrides and additive migration of existing catalog databases.
