# SENTINEL SQLite Backup and Restore

This document describes the first safe backup/restore implementation for the single-node prototype.

## Safety model

- The live database is `sentinel.db` under `SENTINEL_DATA_DIR`.
- SENTINEL enables SQLite WAL mode. **Never back up the live database with `File.Copy`**; committed data may still be present in the WAL.
- `SqliteDatabaseBackup.CreateBackup` uses SQLite's online backup API to create a consistent point-in-time backup.
- A backup is never overwritten. Choose a new filename for every backup.
- `VerifyBackup` runs `PRAGMA integrity_check`.
- Restore is deliberately staged into a **new data directory**. It refuses to overwrite an existing `sentinel.db`.
- After a staged restore is verified, stop SENTINEL, preserve the current data directory, and only then point `SENTINEL_DATA_DIR` at the restored directory. Do not switch the live data directory while the service is running.
- Keep backups on storage with enough free space. A backup on the same phone is not protection against device loss; copy important backups to another trusted device when possible.
- The backup contains messages and device directory data. Treat it as sensitive data and protect access to it.

## Current implementation API

The helper is `Sentinel.Api.Persistence.SqliteDatabaseBackup`.

```csharp
var maintenance = new SqliteDatabaseBackup(dataDirectory);

// Create a new backup file; existing destination files are never overwritten.
maintenance.CreateBackup(backupPath);

// Verify an existing backup.
maintenance.VerifyBackup(backupPath);

// Restore into a new, empty directory; this does not replace the live database.
var restoredDatabase = maintenance.RestoreToNewDirectory(backupPath, stagingDataDirectory);
```

The helper is currently a code-level maintenance capability, not an HTTP endpoint or user-facing dashboard action. This is intentional: the current prototype has no authenticated administrator authorization, so backup/restore controls must not be exposed to every LAN client.

## Verification still required

- Run `dotnet test Sentinel.sln -c Release` on the Mac development machine.
- Confirm backup/restore tests pass.
- After code verification, test a backup of a disposable database on LG V20 and restore it into a separate staging directory.
- Do not overwrite or delete the phone's existing production/test data during this first device test.
