using System.Security.Cryptography;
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

            CREATE TABLE IF NOT EXISTS Devices (
                DeviceId TEXT NOT NULL PRIMARY KEY,
                Code TEXT NOT NULL UNIQUE,
                DisplayName TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<DeviceResponse> RegisterDeviceAsync(
        RegisterDeviceRequest request,
        CancellationToken cancellationToken = default)
    {
        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? "SENTINEL cihazı"
            : request.DisplayName.Trim();
        if (displayName.Length > 32 || displayName.Any(char.IsControl))
            throw new ArgumentException("Display name must be 1-32 printable characters.", nameof(request));

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var update = connection.CreateCommand())
        {
            update.CommandText = """
                UPDATE Devices SET DisplayName = $name WHERE DeviceId = $id;
                """;
            update.Parameters.AddWithValue("$name", displayName);
            update.Parameters.AddWithValue("$id", request.DeviceId.ToString("D"));
            var affected = await update.ExecuteNonQueryAsync(cancellationToken);
            if (affected > 0)
            {
                var existing = await GetDeviceByIdAsync(connection, request.DeviceId, cancellationToken);
                return existing!;
            }
        }

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var code = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8");
            var createdAt = DateTimeOffset.UtcNow;
            await using var insert = connection.CreateCommand();
            insert.CommandText = """
                INSERT OR IGNORE INTO Devices (DeviceId, Code, DisplayName, CreatedAtUtc)
                VALUES ($id, $code, $name, $createdAt);
                """;
            insert.Parameters.AddWithValue("$id", request.DeviceId.ToString("D"));
            insert.Parameters.AddWithValue("$code", code);
            insert.Parameters.AddWithValue("$name", displayName);
            insert.Parameters.AddWithValue("$createdAt", createdAt.ToString("O"));
            if (await insert.ExecuteNonQueryAsync(cancellationToken) == 1)
                return new DeviceResponse(request.DeviceId, code, displayName, createdAt);

            var raced = await GetDeviceByIdAsync(connection, request.DeviceId, cancellationToken);
            if (raced is not null)
                return raced;
        }

        throw new InvalidOperationException("Could not allocate a unique SENTINEL device code.");
    }

    public async Task<DeviceResponse?> GetDeviceByCodeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DeviceId, Code, DisplayName, CreatedAtUtc
            FROM Devices WHERE Code = $code;
            """;
        command.Parameters.AddWithValue("$code", code);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDevice(reader) : null;
    }

    private static async Task<DeviceResponse?> GetDeviceByIdAsync(
        SqliteConnection connection,
        Guid id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DeviceId, Code, DisplayName, CreatedAtUtc
            FROM Devices WHERE DeviceId = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDevice(reader) : null;
    }

    private static DeviceResponse ReadDevice(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)),
        reader.GetString(1),
        reader.GetString(2),
        DateTimeOffset.Parse(reader.GetString(3)));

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
                throw new InvalidOperationException("Message insert did not produce a readable row.");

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
            SELECT m.Id, m.ConversationId, m.SenderId, m.RecipientId, m.Body,
                   m.CreatedAtUtc, m.AcceptedAtUtc, m.Status,
                   d.DisplayName, d.Code
            FROM Messages m
            LEFT JOIN Devices d ON d.DeviceId = m.SenderId
            WHERE m.RecipientId = $recipientId
              AND ($after IS NULL OR m.AcceptedAtUtc > $after)
            ORDER BY m.AcceptedAtUtc ASC, m.Id ASC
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
            messages.Add(ReadMessage(reader));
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
            SELECT m.Id, m.ConversationId, m.SenderId, m.RecipientId, m.Body,
                   m.CreatedAtUtc, m.AcceptedAtUtc, m.Status,
                   d.DisplayName, d.Code
            FROM Messages m
            LEFT JOIN Devices d ON d.DeviceId = m.SenderId
            WHERE m.Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadMessage(reader) : null;
    }

    private static MessageResponse ReadMessage(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)),
        Guid.Parse(reader.GetString(1)),
        Guid.Parse(reader.GetString(2)),
        Guid.Parse(reader.GetString(3)),
        reader.GetString(4),
        DateTimeOffset.Parse(reader.GetString(5)),
        DateTimeOffset.Parse(reader.GetString(6)),
        reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.IsDBNull(9) ? null : reader.GetString(9));
}

public sealed class MessageIdConflictException : Exception { }
