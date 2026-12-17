using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;
using CheaterWatch.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace CheaterWatch.Tests;

public sealed class SqlitePersistenceTests
{
    [Fact]
    public async Task InitializeCreatesAnEmptyWorkspace()
    {
        var path = CreateDatabasePath();
        try
        {
            var database = new SqliteDatabase(path);
            await database.InitializeAsync();

            var overview = await new SqliteWorkspaceRepository(database).GetOverviewAsync();

            Assert.Equal(new WorkspaceOverview(0, 0, 0), overview);
            await database.InitializeAsync();
            Assert.Equal(overview, await new SqliteWorkspaceRepository(database).GetOverviewAsync());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task EvidenceAndSettingsPersistAcrossConnections()
    {
        var path = CreateDatabasePath();
        try
        {
            var database = new SqliteDatabase(path);
            await database.InitializeAsync();
            var evidenceRepository = new SqliteEvidenceRepository(database);
            var session = new SessionRecord(
                Guid.NewGuid(),
                "Roblox",
                null,
                DateTimeOffset.UtcNow,
                null);
            await new SqliteSessionRepository(database).AddAsync(session);
            var capturedAt = new DateTimeOffset(2026, 12, 17, 8, 30, 0, TimeSpan.FromHours(4));
            var evidence = new EvidenceRecord(
                Guid.NewGuid(),
                "match-01.png",
                @"C:\evidence\match-01.png",
                "Manual entry",
                capturedAt,
                DateTimeOffset.UtcNow,
                "Round-end screenshot")
            {
                SessionId = session.Id,
                Sha256 = new string('A', 64),
                FileSizeBytes = 1234,
                DurationSeconds = 12.5
            };

            await evidenceRepository.AddAsync(evidence);
            await database.InitializeAsync();
            var listed = Assert.Single(await evidenceRepository.GetAllAsync());
            var overview = await new SqliteWorkspaceRepository(database).GetOverviewAsync();

            Assert.Equal(evidence.Id, listed.Id);
            Assert.Equal(evidence.FileName, listed.FileName);
            Assert.Equal(evidence.FilePath, listed.FilePath);
            Assert.Equal(evidence.Source, listed.Source);
            Assert.Equal(evidence.Description, listed.Description);
            Assert.Equal(evidence.SessionId, listed.SessionId);
            Assert.Equal(evidence.Sha256, listed.Sha256);
            Assert.Equal(evidence.FileSizeBytes, listed.FileSizeBytes);
            Assert.Equal(evidence.DurationSeconds, listed.DurationSeconds);
            Assert.Equal(capturedAt.UtcDateTime, listed.CapturedAtUtc.UtcDateTime);
            Assert.Equal(1, overview.EvidenceCount);

            IAppSettingsStore settings = new SqliteAppSettingsStore(new SqliteDatabase(path));
            Assert.False(await settings.GetBooleanAsync(AppSettingKeys.ShowFullEvidencePaths, false));
            await settings.SetBooleanAsync(AppSettingKeys.ShowFullEvidencePaths, true);
            Assert.True(await settings.GetBooleanAsync(AppSettingKeys.ShowFullEvidencePaths, false));
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task EvidenceRepositoryRejectsMissingRequiredMetadata()
    {
        var path = CreateDatabasePath();
        try
        {
            var database = new SqliteDatabase(path);
            await database.InitializeAsync();
            var evidence = new EvidenceRecord(
                Guid.NewGuid(),
                " ",
                @"C:\evidence\match-01.png",
                "Manual entry",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                null);

            await Assert.ThrowsAsync<ArgumentException>(() =>
                new SqliteEvidenceRepository(database).AddAsync(evidence));

            Assert.Equal(0, (await new SqliteWorkspaceRepository(database).GetOverviewAsync()).EvidenceCount);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task InitializeRejectsANewerSchemaVersion()
    {
        var path = CreateDatabasePath();
        try
        {
            var database = new SqliteDatabase(path);
            await database.InitializeAsync();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false
            }.ToString();
            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 4;";
            await command.ExecuteNonQueryAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() => database.InitializeAsync());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SchemaUpgradePreservesExistingSessionsAndAddsDetectionSource()
    {
        var path = CreateDatabasePath();
        try
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();
            await using (var connection = new SqliteConnection(connectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    CREATE TABLE Sessions (
                        Id TEXT NOT NULL PRIMARY KEY,
                        Game TEXT NOT NULL,
                        ExternalSessionId TEXT NULL,
                        StartedAtUtc TEXT NOT NULL,
                        EndedAtUtc TEXT NULL
                    );
                    CREATE TABLE EvidenceRecords (
                        Id TEXT NOT NULL PRIMARY KEY,
                        FileName TEXT NOT NULL,
                        FilePath TEXT NOT NULL,
                        Source TEXT NOT NULL,
                        CapturedAtUtc TEXT NOT NULL,
                        AddedAtUtc TEXT NOT NULL,
                        Description TEXT NULL
                    );
                    INSERT INTO Sessions (Id, Game, StartedAtUtc)
                    VALUES ('11111111-1111-1111-1111-111111111111', 'Roblox', '2026-12-17T00:00:00.0000000+00:00');
                    PRAGMA user_version = 1;
                    """;
                await command.ExecuteNonQueryAsync();
            }

            var database = new SqliteDatabase(path);
            await database.InitializeAsync();
            var session = Assert.Single(await new SqliteSessionRepository(database).GetAllAsync());

            Assert.Equal("Roblox", session.Game);
            Assert.Equal("Manual", session.DetectionSource);
            Assert.Null(session.EndedAtUtc);
            await database.InitializeAsync();
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SessionRepositoryPersistsAndEndsDetectedSessions()
    {
        var path = CreateDatabasePath();
        try
        {
            var database = new SqliteDatabase(path);
            await database.InitializeAsync();
            var repository = new SqliteSessionRepository(database);
            var session = new SessionRecord(
                Guid.NewGuid(),
                "RainbowSixSiege",
                null,
                DateTimeOffset.UtcNow.AddMinutes(-1),
                null)
            {
                DetectionSource = "Windows process monitoring"
            };
            await repository.AddAsync(session);
            var endedAt = DateTimeOffset.UtcNow;

            Assert.True(await repository.EndAsync(session.Id, endedAt));
            Assert.False(await repository.EndAsync(session.Id, endedAt));
            var saved = Assert.Single(await repository.GetAllAsync());

            Assert.Equal(session.DetectionSource, saved.DetectionSource);
            Assert.Equal(endedAt.UtcDateTime, saved.EndedAtUtc?.UtcDateTime);
            Assert.Empty(await repository.GetOpenAsync());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    private static string CreateDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"cheaterwatch-{Guid.NewGuid():N}.db");

    private static void DeleteDatabase(string path)
    {
        foreach (var file in new[] { path, $"{path}-shm", $"{path}-wal" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
