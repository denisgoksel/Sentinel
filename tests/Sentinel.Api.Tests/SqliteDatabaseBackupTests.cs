using Sentinel.Api.Messaging;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class SqliteDatabaseBackupTests
{
    [Fact]
    public async Task BackupAndRestore_PreserveCommittedMessages()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var sourceDirectory = Path.Combine(root, "source");
            var backupPath = Path.Combine(root, "backups", "sentinel-test.bak");
            var restoredDirectory = Path.Combine(root, "restored");
            var store = new SqliteMessageStore(sourceDirectory);
            await store.InitializeAsync();

            var request = new SubmitMessageRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Backup verification message");
            await store.SaveAsync(request);

            var backup = new SqliteDatabaseBackup(sourceDirectory);
            backup.CreateBackup(backupPath);
            backup.VerifyBackup(backupPath);

            var restoredDatabasePath = backup.RestoreToNewDirectory(backupPath, restoredDirectory);
            Assert.True(File.Exists(restoredDatabasePath));

            var restoredStore = new SqliteMessageStore(restoredDirectory);
            await restoredStore.InitializeAsync();
            var messages = await restoredStore.GetForRecipientAsync(request.RecipientId, null, 50);

            var restoredMessage = Assert.Single(messages);
            Assert.Equal(request.Id, restoredMessage.Id);
            Assert.Equal(request.Body, restoredMessage.Body);
            Assert.Equal(request.SenderId, restoredMessage.SenderId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task RestoreToNewDirectory_RefusesToOverwriteExistingDatabase()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var sourceDirectory = Path.Combine(root, "source");
            var backupPath = Path.Combine(root, "sentinel.bak");
            var destinationDirectory = Path.Combine(root, "existing");
            var store = new SqliteMessageStore(sourceDirectory);
            await store.InitializeAsync();

            var backup = new SqliteDatabaseBackup(sourceDirectory);
            backup.CreateBackup(backupPath);

            Directory.CreateDirectory(destinationDirectory);
            var existingDatabasePath = Path.Combine(destinationDirectory, "sentinel.db");
            await File.WriteAllTextAsync(existingDatabasePath, "preserve existing data");

            Assert.Throws<IOException>(() =>
                backup.RestoreToNewDirectory(backupPath, destinationDirectory));

            Assert.Equal("preserve existing data", await File.ReadAllTextAsync(existingDatabasePath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CreateBackup_RefusesToOverwriteExistingBackup()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var sourceDirectory = Path.Combine(root, "source");
            var backupPath = Path.Combine(root, "sentinel.bak");
            var store = new SqliteMessageStore(sourceDirectory);
            await store.InitializeAsync();
            await File.WriteAllTextAsync(backupPath, "keep this file");

            var backup = new SqliteDatabaseBackup(sourceDirectory);

            Assert.Throws<IOException>(() => backup.CreateBackup(backupPath));
            Assert.Equal("keep this file", await File.ReadAllTextAsync(backupPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-backup-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
