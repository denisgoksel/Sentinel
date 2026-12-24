namespace Sentinel.Api.ContentCatalog;

/// <summary>
/// Metadata for an item in the shared offline content catalog.
/// Physical file storage is intentionally handled by a separate storage layer.
/// </summary>
public sealed record ContentCatalogItem(
    Guid Id,
    string ContentType,
    string Title,
    string? Description,
    Guid? CategoryId,
    string? StorageKey,
    string? SourceName,
    string? SourceUri,
    string? LicenseCode,
    string? LicenseUri,
    long? FileSizeBytes,
    string? MimeType,
    string? Sha256,
    int ContentVersion,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset AddedAtUtc);

public sealed record ContentCategory(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset CreatedAtUtc);

public sealed record ContentTag(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAtUtc);
