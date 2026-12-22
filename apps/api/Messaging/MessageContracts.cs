namespace Sentinel.Api.Messaging;

public sealed record SubmitMessageRequest(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    Guid RecipientId,
    string? Body);

public sealed record MessageResponse(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    Guid RecipientId,
    string Body,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset AcceptedAtUtc,
    string Status,
    string? SenderName = null,
    string? SenderCode = null);

public sealed record MessageSubmissionResult(
    MessageResponse Message,
    bool WasCreated);

public sealed record RegisterDeviceRequest(Guid DeviceId, string? DisplayName);

public sealed record DeviceResponse(
    Guid DeviceId,
    string Code,
    string DisplayName,
    DateTimeOffset CreatedAtUtc);
