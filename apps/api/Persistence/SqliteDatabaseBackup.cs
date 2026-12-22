using Microsoft.Data.Sqlite;

namespace Sentinel.Api.Persistence;

/// <summary>
/// Creates consistent SQLite backups and restores them into a NEW data directory.
/// Restore intentionally never overwrites an existing database: the operator can
/// validate the staged restore before switching the stopped service to that directory.
/// </summary>
public sealed class SqliteDatabaseBackup
{
    private const string DatabaseFileName = "sentinel.db";
    private readonly string _sourceDatabasePath;

    public SqliteDatabaseBackup(string dataDirectory)
    {
        _sourceDatabasePath = Path.Combine(Path.GetFullPath(dataDirectory), DatabaseFileName);
    }

    /// <summary>
    /// Creates a consistent point-in-time backup using SQLite's online backup API.
    /// This includes committed changes held in the WAL; do not replace this with File.Copy.
    /// The destination must not already exist.
    /// </summary>
    public void CreateBackup(string destinationPath)
    {
        if (!File.Exists(_sourceDatabasePath))
            throw new FileNotFoundException("The SENTINEL database does not exist.", _sourceDatabasePath);

        var fullDestinationPath = Path.GetFullPath(destinationPath);
        EnsureDifferentPath(_sourceDatabasePath, fullDestinationPath);
        var destinationDirectory = Path.GetDirectoryName(fullDestinationPath)
            ?? throw new ArgumentException("A backup directory is required.", nameof(destinationPath));
        Directory.CreateDirectory(destinationDirectory);

        if (File.Exists(fullDestinationPath))
            throw new IOException("The backup destination already exists; backups are never overwritten.");

        try
        {
            using var source = OpenConnection(_sourceDatabasePath, SqliteOpenMode.ReadWrite);
            using var destination = OpenConnection(fullDestinationPath, SqliteOpenMode.ReadWriteCreate);
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
            destination.Close();
            VerifyBackup(fullDestinationPath);
        }
        catch
        {
            DeleteDatabaseFiles(fullDestinationPath);
            throw;
        }
    }

    /// <summary>Runs SQLite integrity_check against a backup without modifying it.</summary>
    public void VerifyBackup(string backupPath)
    {
        var fullPath = Path.GetFullPath(backupPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The backup file was not found.", fullPath);

        using var connection = OpenConnection(fullPath, SqliteOpenMode.ReadOnly);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        var result = command.ExecuteScalar()?.ToString();
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SQLite backup integrity check failed: {result ?? "no result"}.");
    }

    /// <summary>
    /// Restores a verified backup into a new, empty data directory.
    /// It deliberately refuses to overwrite sentinel.db. Stop SENTINEL before
    /// switching its configured data directory to the restored directory.
    /// </summary>
    public string RestoreToNewDirectory(string backupPath, string destinationDataDirectory)
    {
        var fullBackupPath = Path.GetFullPath(backupPath);
        VerifyBackup(fullBackupPath);

        var fullDestinationDirectory = Path.GetFullPath(destinationDataDirectory);
        Directory.CreateDirectory(fullDestinationDirectory);
        var destinationDatabasePath = Path.Combine(fullDestinationDirectory, DatabaseFileName);
        EnsureDifferentPath(fullBackupPath, destinationDatabasePath);

        if (File.Exists(destinationDatabasePath))
            throw new IOException("The destination already contains sentinel.db; restore will not overwrite existing data.");

        try
        {
            using var source = OpenConnection(fullBackupPath, SqliteOpenMode.ReadOnly);
            using var destination = OpenConnection(destinationDatabasePath, SqliteOpenMode.ReadWriteCreate);
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
            destination.Close();

            VerifyBackup(destinationDatabasePath);
            return destinationDatabasePath;
        }
        catch
        {
            DeleteDatabaseFiles(destinationDatabasePath);
            throw;
        }
    }

    private static SqliteConnection OpenConnection(string path, SqliteOpenMode mode)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Cache = SqliteCacheMode.Private,
            Pooling = false
        };
        return new SqliteConnection(builder.ToString());
    }

    private static void EnsureDifferentPath(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison))
            throw new ArgumentException("Source and destination paths must be different.");
    }

    private static void DeleteDatabaseFiles(string databasePath)
    {
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var path = databasePath + suffix;
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
