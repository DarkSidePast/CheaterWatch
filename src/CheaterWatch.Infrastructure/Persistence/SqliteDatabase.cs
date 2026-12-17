using Microsoft.Data.Sqlite;

namespace CheaterWatch.Infrastructure.Persistence;

public sealed class SqliteDatabase(string databasePath)
{
    private const int CurrentSchemaVersion = 3;
    private readonly string _databasePath = string.IsNullOrWhiteSpace(databasePath)
        ? throw new ArgumentException("A database path is required.", nameof(databasePath))
        : databasePath;
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        ForeignKeys = true,
        Pooling = false
    }.ToString();

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        await using var versionCommand = connection.CreateCommand();
        versionCommand.Transaction = transaction;
        versionCommand.CommandText = "PRAGMA user_version;";
        var currentVersion = Convert.ToInt32(
            await versionCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));

        if (currentVersion > CurrentSchemaVersion)
        {
            throw new InvalidOperationException(
                $"Database schema version {currentVersion} is newer than supported version {CurrentSchemaVersion}.");
        }

        if (currentVersion == CurrentSchemaVersion)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (currentVersion == 1)
        {
            await using var upgrade = connection.CreateCommand();
            upgrade.Transaction = transaction;
            upgrade.CommandText =
                """
                ALTER TABLE Sessions
                    ADD COLUMN DetectionSource TEXT NOT NULL DEFAULT 'Manual';
                PRAGMA user_version = 2;
                """;
            await upgrade.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (currentVersion == 2)
        {
            await using var upgrade = connection.CreateCommand();
            upgrade.Transaction = transaction;
            upgrade.CommandText =
                """
                ALTER TABLE EvidenceRecords ADD COLUMN SessionId TEXT NULL REFERENCES Sessions (Id);
                ALTER TABLE EvidenceRecords ADD COLUMN Sha256 TEXT NULL;
                ALTER TABLE EvidenceRecords ADD COLUMN FileSizeBytes INTEGER NULL;
                ALTER TABLE EvidenceRecords ADD COLUMN DurationSeconds REAL NULL;
                CREATE INDEX IF NOT EXISTS IX_EvidenceRecords_SessionId ON EvidenceRecords (SessionId);
                PRAGMA user_version = 3;
                """;
            await upgrade.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        await using var migration = connection.CreateCommand();
        migration.Transaction = transaction;
        migration.CommandText =
            $"""
            CREATE TABLE IF NOT EXISTS EvidenceRecords (
                Id TEXT NOT NULL PRIMARY KEY,
                FileName TEXT NOT NULL,
                FilePath TEXT NOT NULL,
                Source TEXT NOT NULL,
                CapturedAtUtc TEXT NOT NULL,
                AddedAtUtc TEXT NOT NULL,
                Description TEXT NULL,
                SessionId TEXT NULL REFERENCES Sessions (Id),
                Sha256 TEXT NULL,
                FileSizeBytes INTEGER NULL,
                DurationSeconds REAL NULL
            );
            CREATE INDEX IF NOT EXISTS IX_EvidenceRecords_AddedAtUtc
                ON EvidenceRecords (AddedAtUtc DESC);
            CREATE INDEX IF NOT EXISTS IX_EvidenceRecords_SessionId
                ON EvidenceRecords (SessionId);

            CREATE TABLE IF NOT EXISTS Sessions (
                Id TEXT NOT NULL PRIMARY KEY,
                Game TEXT NOT NULL,
                ExternalSessionId TEXT NULL,
                StartedAtUtc TEXT NOT NULL,
                EndedAtUtc TEXT NULL,
                DetectionSource TEXT NOT NULL DEFAULT 'Manual'
            );

            CREATE TABLE IF NOT EXISTS Observations (
                Id TEXT NOT NULL PRIMARY KEY,
                SessionId TEXT NULL REFERENCES Sessions (Id),
                Observation TEXT NOT NULL,
                Assessment TEXT NULL,
                ObservedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AppSettings (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            );

            PRAGMA user_version = {CurrentSchemaVersion};
            """;
        await migration.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    internal async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
