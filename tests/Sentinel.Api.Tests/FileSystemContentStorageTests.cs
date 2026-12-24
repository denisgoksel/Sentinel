using System.Security.Cryptography;
using Sentinel.Api.ContentCatalog;

namespace Sentinel.Api.Tests;

public sealed class FileSystemContentStorageTests
{
    [Fact]
    public async Task SaveAsync_StreamsContentAndReturnsOpaqueKeySizeAndSha256()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var storage = new FileSystemContentStorage(Path.Combine(root, "content"));
            var bytes = Enumerable.Range(0, 256 * 1024)
                .Select(value => (byte)(value % 251))
                .ToArray();

            var stored = await storage.SaveAsync(new MemoryStream(bytes));

            Assert.Equal(bytes.LongLength, stored.LengthBytes);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), stored.Sha256);
            Assert.Matches("^[0-9a-f]{32}$", stored.StorageKey);
            Assert.False(stored.StorageKey.Contains(Path.DirectorySeparatorChar));

            await using var readStream = await storage.OpenReadAsync(stored.StorageKey);
            using var result = new MemoryStream();
            await readStream.CopyToAsync(result);

            Assert.Equal(bytes, result.ToArray());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_CleansTemporaryFileWhenCancelled()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var storageRoot = Path.Combine(root, "content");
            var storage = new FileSystemContentStorage(storageRoot);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                storage.SaveAsync(new MemoryStream([1, 2, 3]), cancellation.Token));

            Assert.Empty(Directory.GetFiles(storageRoot));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task OpenReadAsync_RejectsPathLikeStorageKeys()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var storage = new FileSystemContentStorage(root);

            await Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                await storage.OpenReadAsync("../sentinel.db");
            });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_RemovesOnlyTheRequestedStoredFile()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var storage = new FileSystemContentStorage(root);
            var first = await storage.SaveAsync(new MemoryStream([1, 2, 3]));
            var second = await storage.SaveAsync(new MemoryStream([4, 5, 6]));

            Assert.True(await storage.DeleteAsync(first.StorageKey));
            Assert.False(await storage.DeleteAsync(first.StorageKey));

            await using var remaining = await storage.OpenReadAsync(second.StorageKey);
            Assert.Equal(3L, remaining.Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task OpenReadAsync_ReportsUnavailableStorageRoot()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var missingStorage = Path.Combine(root, "not-mounted");
            var storage = new FileSystemContentStorage(missingStorage);

            var exception = await Assert.ThrowsAsync<ContentStorageUnavailableException>(async () =>
            {
                await storage.OpenReadAsync(Guid.NewGuid().ToString("N"));
            });

            Assert.Contains("not mounted or available", exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-content-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
