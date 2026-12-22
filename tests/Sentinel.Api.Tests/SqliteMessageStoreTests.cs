using Sentinel.Api.Messaging;
using Sentinel.Api.Persistence;

namespace Sentinel.Api.Tests;

public sealed class SqliteMessageStoreTests
{
    [Fact]
    public async Task SaveAsync_PersistsMessage_AndReturnsExistingMessageForExactRetry()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteMessageStore(root);
            await store.InitializeAsync();
            var request = CreateRequest();

            var first = await store.SaveAsync(request);
            var retry = await store.SaveAsync(request);

            Assert.True(first.WasCreated);
            Assert.False(retry.WasCreated);
            Assert.Equal(first.Message.Id, retry.Message.Id);
            Assert.Equal(first.Message.AcceptedAtUtc, retry.Message.AcceptedAtUtc);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_RejectsSameIdWithDifferentPayload()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteMessageStore(root);
            await store.InitializeAsync();
            var request = CreateRequest();
            await store.SaveAsync(request);

            var conflicting = request with { Body = "different payload" };

            await Assert.ThrowsAsync<MessageIdConflictException>(
                () => store.SaveAsync(conflicting));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GetForRecipientAsync_ReturnsOnlyMatchingRecipientMessages()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteMessageStore(root);
            await store.InitializeAsync();
            var first = CreateRequest();
            var second = CreateRequest() with { RecipientId = Guid.NewGuid() };
            await store.SaveAsync(first);
            await store.SaveAsync(second);

            var messages = await store.GetForRecipientAsync(first.RecipientId, null, 50);

            var message = Assert.Single(messages);
            Assert.Equal(first.Id, message.Id);
            Assert.Equal(first.RecipientId, message.RecipientId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }


    [Fact]
    public async Task RegisterDeviceAsync_AssignsStableEightDigitCode_AndLookupFindsDevice()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteMessageStore(root);
            await store.InitializeAsync();
            var deviceId = Guid.NewGuid();

            var first = await store.RegisterDeviceAsync(new RegisterDeviceRequest(deviceId, "Deniz iPhone"));
            var second = await store.RegisterDeviceAsync(new RegisterDeviceRequest(deviceId, "Deniz iPhone yeni"));
            var found = await store.GetDeviceByCodeAsync(first.Code);

            Assert.Matches(@"^\\d{8}$", first.Code);
            Assert.Equal(first.Code, second.Code);
            Assert.Equal("Deniz iPhone yeni", second.DisplayName);
            Assert.Equal(deviceId, found!.DeviceId);
            Assert.Equal(first.Code, found.Code);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GetForRecipientAsync_IncludesSenderDirectoryDetailsForUnknownContactInbox()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var store = new SqliteMessageStore(root);
            await store.InitializeAsync();
            var senderId = Guid.NewGuid();
            var recipientId = Guid.NewGuid();
            var sender = await store.RegisterDeviceAsync(new RegisterDeviceRequest(senderId, "Acil durum telefonu"));
            var request = CreateRequest() with { SenderId = senderId, RecipientId = recipientId };
            await store.SaveAsync(request);

            var messages = await store.GetForRecipientAsync(recipientId, null, 50);
            var message = Assert.Single(messages);

            Assert.Equal("Acil durum telefonu", message.SenderName);
            Assert.Equal(sender.Code, message.SenderCode);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static SubmitMessageRequest CreateRequest() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        "SENTINEL test message");

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sentinel-sqlite-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
