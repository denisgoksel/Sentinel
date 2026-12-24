# SENTINEL Storage Health

## Endpoint

`GET /health/storage` returns a read-only snapshot of the configured content volume and catalog.

The response includes:
- Overall `status`: `ready` or `degraded`.
- `storageRoot`: configured directory's final folder name only. Absolute filesystem paths are never returned.
- `storageDirectoryExists`: whether the configured content directory is currently present (useful for detecting an unplugged/unmounted microSD path).
- `volumeStatus`, `totalBytes`, `availableBytes`: filesystem capacity when the runtime can query it.
- `contentItemCount`, `catalogPayloadBytes`, `catalogStatus`: SQLite catalog totals.
- `checkedAtUtc`: snapshot time.

The endpoint opens SQLite in read-only mode and never creates a missing content directory or database. If storage or catalog checks cannot be completed, the response is marked `degraded`; unavailable numeric measurements are `null`.

## Security and limitations

- No absolute host path, storage key, file name, message, or private device data is exposed.
- The endpoint is diagnostic, not a storage benchmark.
- Capacity values describe the filesystem containing the configured content directory. They do not prove that a removable card is physically present if the configured directory resolves to a different mounted volume. The LG V20 microSD mount path still requires on-device verification.
- This endpoint is read-only and does not alter the live database or content files.
