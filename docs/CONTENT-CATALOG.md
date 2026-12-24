# SENTINEL Content Catalog — Initial Data Model

## Purpose

The content catalog is the shared metadata layer for Wikipedia/ZIM entries, PDF and e-book library items, emergency guides, practical knowledge, videos, offline map packages and shared files.

The catalog stores metadata in the existing `sentinel.db`. Binary payloads do **not** belong in SQLite; a separate filesystem storage abstraction is planned for S1-04. This first slice creates the schema and typed metadata records only. It does not add public catalog CRUD or upload endpoints.

## Tables

### ContentItems

One row per catalog item.

| Field | Meaning |
|---|---|
| Id | Stable UUID primary key |
| ContentType | Extensible type key such as `article`, `document`, `guide`, `video`, `map`, `recipe` or `file` |
| Title | Required display title (1–200 characters) |
| Description | Optional summary (up to 4,000 characters) |
| CategoryId | Optional category reference; becomes NULL if category is removed |
| StorageKey | Optional unique opaque key for a filesystem payload; NULL for metadata-only items |
| SourceName / SourceUri | Optional origin/publisher and source reference |
| LicenseCode / LicenseUri | Optional license identifier and license reference |
| FileSizeBytes | Optional non-negative payload size |
| MimeType | Optional media type |
| Sha256 | Optional lowercase 64-character SHA-256 digest |
| ContentVersion | Positive content revision, defaults to 1 |
| PublicationStatus | `draft` by default; public content must be explicitly marked `published` |
| ReviewedAtUtc | Required for public emergency-guide visibility; records review timestamp |
| CreatedAtUtc | UTC timestamp recorded for the catalog item |
| AddedAtUtc | UTC timestamp when this node added/imported the item |

The content type is deliberately a bounded string rather than a closed enum so future modules can add types without a schema migration.

### ContentCategories

Normalized category records with case-insensitive unique names. A content item can have zero or one category in this first version.

### ContentTags and ContentItemTags

Tags are normalized and case-insensitive. `ContentItemTags` provides a many-to-many relationship and prevents duplicate item/tag pairs.

## Indexes and integrity

- Content type + newest-added ordering.
- Category + newest-added ordering.
- Case-insensitive title lookup.
- Tag-to-content lookup.
- Foreign keys: deleting a category leaves its content items intact and clears their category; deleting a content item or tag removes link rows.
- SQLite checks reject blank/oversized titles and types, negative file sizes, invalid SHA-256 strings and non-positive content versions.

## Deliberate boundaries

- Binary payloads are stored outside SQLite through the filesystem storage abstraction described in `docs/CONTENT-STORAGE.md`; the catalog stores only an opaque `StorageKey`.
- Emergency-guide metadata has read-only public endpoints. Public visibility requires both `PublicationStatus = 'published'` and a non-null `ReviewedAtUtc`; all existing rows migrate as `draft`. No unauthenticated write/publish operation exists.
- No category/tag CRUD service or operator publishing workflow yet. Content must be curated offline until a secure operator workflow exists.
- No full-text search index yet; search behavior will be chosen after the initial content types and expected device limits are measured.
- Existing Messages and Devices tables remain in the same database and are not modified by this schema.

## Implementation

- `apps/api/ContentCatalog/ContentCatalogItem.cs` defines the typed catalog metadata records.
- `apps/api/Persistence/SqliteContentCatalogStore.cs` creates the schema idempotently, performs the additive `StorageKey` migration, and enables SQLite foreign-key enforcement for its connections.
- Existing databases gain the nullable `StorageKey` column without replacing catalog rows; non-null keys have a unique partial index.
- API startup initializes the catalog schema alongside the existing message store.
- `tests/Sentinel.Api.Tests/SqliteContentCatalogStoreTests.cs` covers coexistence with messaging tables, schema idempotency, indexes, constraints and relationships.
