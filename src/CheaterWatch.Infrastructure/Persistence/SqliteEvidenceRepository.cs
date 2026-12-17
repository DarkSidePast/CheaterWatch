using System.Globalization;
using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;
using Microsoft.Data.Sqlite;

namespace CheaterWatch.Infrastructure.Persistence;

public sealed class SqliteEvidenceRepository(SqliteDatabase database) : IEvidenceRepository
{
    public async Task<IReadOnlyList<EvidenceRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, FileName, FilePath, Source, CapturedAtUtc, AddedAtUtc, Description,
                   SessionId, Sha256, FileSizeBytes, DurationSeconds
            FROM EvidenceRecords
            ORDER BY AddedAtUtc DESC, Id;
            """;

        var evidence = new List<EvidenceRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            evidence.Add(ReadEvidenceRecord(reader));
        }

        return evidence;
    }

    public async Task AddAsync(EvidenceRecord evidence, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.Id == Guid.Empty)
        {
            throw new ArgumentException("Evidence must have a non-empty ID.", nameof(evidence));
        }

        if (string.IsNullOrWhiteSpace(evidence.FileName) ||
            string.IsNullOrWhiteSpace(evidence.FilePath) ||
            string.IsNullOrWhiteSpace(evidence.Source))
        {
            throw new ArgumentException("Evidence filename, path, and source are required.", nameof(evidence));
        }

        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO EvidenceRecords
                (Id, FileName, FilePath, Source, CapturedAtUtc, AddedAtUtc, Description,
                 SessionId, Sha256, FileSizeBytes, DurationSeconds)
            VALUES
                ($id, $fileName, $filePath, $source, $capturedAtUtc, $addedAtUtc, $description,
                 $sessionId, $sha256, $fileSizeBytes, $durationSeconds);
            """;
        command.Parameters.AddWithValue("$id", evidence.Id.ToString("D"));
        command.Parameters.AddWithValue("$fileName", evidence.FileName);
        command.Parameters.AddWithValue("$filePath", evidence.FilePath);
        command.Parameters.AddWithValue("$source", evidence.Source);
        command.Parameters.AddWithValue("$capturedAtUtc", FormatDate(evidence.CapturedAtUtc));
        command.Parameters.AddWithValue("$addedAtUtc", FormatDate(evidence.AddedAtUtc));
        command.Parameters.AddWithValue("$description", (object?)evidence.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("$sessionId", (object?)evidence.SessionId?.ToString("D") ?? DBNull.Value);
        command.Parameters.AddWithValue("$sha256", (object?)evidence.Sha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$fileSizeBytes", (object?)evidence.FileSizeBytes ?? DBNull.Value);
        command.Parameters.AddWithValue("$durationSeconds", (object?)evidence.DurationSeconds ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static EvidenceRecord ReadEvidenceRecord(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            ParseDate(reader.GetString(4)),
            ParseDate(reader.GetString(5)),
            reader.IsDBNull(6) ? null : reader.GetString(6))
        {
            SessionId = reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)),
            Sha256 = reader.IsDBNull(8) ? null : reader.GetString(8),
            FileSizeBytes = reader.IsDBNull(9) ? null : reader.GetInt64(9),
            DurationSeconds = reader.IsDBNull(10) ? null : reader.GetDouble(10)
        };

    private static string FormatDate(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
