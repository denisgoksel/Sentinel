using System.Security.Cryptography;

namespace Sentinel.Api.ContentCatalog;

/// <summary>
/// Stores binary content outside SQLite. Callers receive an opaque storage key,
/// never a filesystem path. Writes are streamed to a temporary file and then
/// atomically moved into place on the same filesystem.
/// </summary>
public interface IContentFileStorage
{
    Task<StoredContentFile> SaveAsync(Stream source, CancellationToken cancellationToken = default);
    ValueTask<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}

public sealed record StoredContentFile(string StorageKey, long LengthBytes, string Sha256);

public sealed class ContentStorageUnavailableException : IOException
{
    public ContentStorageUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class FileSystemContentStorage : IContentFileStorage
{
    private const int BufferSize = 64 * 1024;
    private readonly string _rootDirectory;

    public FileSystemContentStorage(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _rootDirectory = Path.GetFullPath(rootDirectory);
    }

    public async Task<StoredContentFile> SaveAsync(
        Stream source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
            throw new ArgumentException("The source stream must be readable.", nameof(source));

        try
        {
            Directory.CreateDirectory(_rootDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ContentStorageUnavailableException(
                "The configured SENTINEL content storage location is not available or writable.",
                exception);
        }

        var id = Guid.NewGuid().ToString("N");
        var temporaryPath = Path.Combine(_rootDirectory, $".{id}.tmp");
        var destinationPath = GetFilePath(id);
        var completed = false;

        try
        {
            long length = 0;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[BufferSize];

            await using (var destination = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                while (true)
                {
                    var read = await source.ReadAsync(buffer.AsMemory(), cancellationToken);
                    if (read == 0)
                        break;

                    length = checked(length + read);
                    hash.AppendData(buffer, 0, read);
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                await destination.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, destinationPath, overwrite: false);
            completed = true;

            return new StoredContentFile(
                id,
                length,
                Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally
        {
            if (!completed)
            {
                try
                {
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }
                catch (IOException)
                {
                    // Preserve the original write/cancellation exception.
                }
                catch (UnauthorizedAccessException)
                {
                    // Preserve the original write/cancellation exception.
                }
            }
        }
    }

    public ValueTask<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureRootAvailable();

        var path = GetFilePath(storageKey);
        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return ValueTask.FromResult(stream);
    }

    public Task<bool> DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureRootAvailable();

        var path = GetFilePath(storageKey);
        if (!File.Exists(path))
            return Task.FromResult(false);

        File.Delete(path);
        return Task.FromResult(true);
    }

    private void EnsureRootAvailable()
    {
        if (!Directory.Exists(_rootDirectory))
        {
            throw new ContentStorageUnavailableException(
                "The configured SENTINEL content storage location is not mounted or available.",
                new DirectoryNotFoundException(_rootDirectory));
        }
    }

    private string GetFilePath(string storageKey)
    {
        if (!Guid.TryParseExact(storageKey, "N", out var id) ||
            !string.Equals(storageKey, id.ToString("N"), StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The storage key is invalid.", nameof(storageKey));
        }

        return Path.Combine(_rootDirectory, $"{id:N}.blob");
    }
}
