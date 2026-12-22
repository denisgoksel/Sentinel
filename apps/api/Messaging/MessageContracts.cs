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
    string Status);

public sealed record MessageSubmissionResult(
    MessageResponse Message,
    bool WasCreated);
