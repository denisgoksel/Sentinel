using Microsoft.Data.Sqlite;
using Sentinel.Api.Messaging;

namespace Sentinel.Api.Persistence;

public sealed class SqliteMessageStore
{
    private readonly string _connectionString;

    public SqliteMessageStore(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "sentinel.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = FULL;
                PRAGMA busy_timeout = 5000;
                """;
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Messages (
                Id TEXT NOT NULL PRIMARY KEY,
                ConversationId TEXT NOT NULL,
                SenderId TEXT NOT NULL,
                RecipientId TEXT NOT NULL,
                Body TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                AcceptedAtUtc TEXT NOT NULL,
                Status TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Messages_Recipient_AcceptedAt
                ON Messages (RecipientId, AcceptedAtUtc, Id);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<MessageSubmissionResult> SaveAsync(
        SubmitMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var timestamp = now.ToString("O");

        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT OR IGNORE INTO Messages
                    (Id, ConversationId, SenderId, RecipientId, Body, CreatedAtUtc, AcceptedAtUtc, Status)
                VALUES
                    ($id, $conversationId, $senderId, $recipientId, $body, $createdAtUtc, $acceptedAtUtc, 'accepted');
                """;
            insert.Parameters.AddWithValue("$id", request.Id.ToString("D"));
            insert.Parameters.AddWithValue("$conversationId", request.ConversationId.ToString("D"));
            insert.Parameters.AddWithValue("$senderId", request.SenderId.ToString("D"));
            insert.Parameters.AddWithValue("$recipientId", request.RecipientId.ToString("D"));
            insert.Parameters.AddWithValue("$body", request.Body!);
            insert.Parameters.AddWithValue("$createdAtUtc", timestamp);
            insert.Parameters.AddWithValue("$acceptedAtUtc", timestamp);
            var affected = await insert.ExecuteNonQueryAsync(cancellationToken);

            var existing = await ReadByIdAsync(connection, (SqliteTransaction)transaction, request.Id, cancellationToken);
            if (existing is null)
            {
                throw new InvalidOperationException("Message insert did not produce a readable row.");
            }

            var matches = existing.ConversationId == request.ConversationId
                && existing.SenderId == request.SenderId
                && existing.RecipientId == request.RecipientId
                && string.Equals(existing.Body, request.Body, StringComparison.Ordinal);

            if (!matches)
            {
                await transaction.RollbackAsync(cancellationToken);
                throw new MessageIdConflictException();
            }

            await transaction.CommitAsync(cancellationToken);
            return new MessageSubmissionResult(existing, affected == 1);
        }
    }

    public async Task<IReadOnlyList<MessageResponse>> GetForRecipientAsync(
        Guid recipientId,
        DateTimeOffset? after,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ConversationId, SenderId, RecipientId, Body, CreatedAtUtc, AcceptedAtUtc, Status
            FROM Messages
            WHERE RecipientId = $recipientId
              AND ($after IS NULL OR AcceptedAtUtc > $after)
            ORDER BY AcceptedAtUtc ASC, Id ASC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$recipientId", recipientId.ToString("D"));
        command.Parameters.AddWithValue("$after", after?.ToUniversalTime().ToString("O") is { } value
            ? value
            : DBNull.Value);
        command.Parameters.AddWithValue("$limit", limit);

        var messages = new List<MessageResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            messages.Add(new MessageResponse(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                Guid.Parse(reader.GetString(2)),
                Guid.Parse(reader.GetString(3)),
                reader.GetString(4),
                DateTimeOffset.Parse(reader.GetString(5)),
                DateTimeOffset.Parse(reader.GetString(6)),
                reader.GetString(7)));
        }

        return messages;
    }

    private static async Task<MessageResponse?> ReadByIdAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id, ConversationId, SenderId, RecipientId, Body, CreatedAtUtc, AcceptedAtUtc, Status
            FROM Messages
            WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new MessageResponse(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            Guid.Parse(reader.GetString(2)),
            Guid.Parse(reader.GetString(3)),
            reader.GetString(4),
            DateTimeOffset.Parse(reader.GetString(5)),
            DateTimeOffset.Parse(reader.GetString(6)),
            reader.GetString(7));
    }
}

public sealed class MessageIdConflictException : Exception { }
