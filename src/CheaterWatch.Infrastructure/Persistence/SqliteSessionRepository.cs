using System.Globalization;
using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;

namespace CheaterWatch.Infrastructure.Persistence;

public sealed class SqliteSessionRepository(SqliteDatabase database) : ISessionRepository
{
    public Task<IReadOnlyList<SessionRecord>> GetAllAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(openOnly: false, cancellationToken);

    public Task<IReadOnlyList<SessionRecord>> GetOpenAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(openOnly: true, cancellationToken);

    public async Task AddAsync(SessionRecord session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Id == Guid.Empty ||
            string.IsNullOrWhiteSpace(session.Game) ||
            string.IsNullOrWhiteSpace(session.DetectionSource))
        {
            throw new ArgumentException("Session ID, game, and detection source are required.", nameof(session));
        }

        if (session.EndedAtUtc < session.StartedAtUtc)
        {
            throw new ArgumentException("A session cannot end before it starts.", nameof(session));
        }

        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Sessions
                (Id, Game, ExternalSessionId, StartedAtUtc, EndedAtUtc, DetectionSource)
            VALUES
                ($id, $game, $externalSessionId, $startedAtUtc, $endedAtUtc, $detectionSource);
            """;
        command.Parameters.AddWithValue("$id", session.Id.ToString("D"));
        command.Parameters.AddWithValue("$game", session.Game);
        command.Parameters.AddWithValue("$externalSessionId", (object?)session.ExternalSessionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$startedAtUtc", FormatDate(session.StartedAtUtc));
        command.Parameters.AddWithValue(
            "$endedAtUtc",
            session.EndedAtUtc is { } endedAtUtc ? FormatDate(endedAtUtc) : DBNull.Value);
        command.Parameters.AddWithValue("$detectionSource", session.DetectionSource);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> EndAsync(
        Guid sessionId,
        DateTimeOffset endedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
        }

        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE Sessions
            SET EndedAtUtc = $endedAtUtc
            WHERE Id = $id AND EndedAtUtc IS NULL AND StartedAtUtc <= $endedAtUtc;
            """;
        command.Parameters.AddWithValue("$id", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$endedAtUtc", FormatDate(endedAtUtc));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
    }

    private async Task<IReadOnlyList<SessionRecord>> ReadAsync(
        bool openOnly,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = openOnly
            ? """
              SELECT Id, Game, ExternalSessionId, StartedAtUtc, EndedAtUtc, DetectionSource
              FROM Sessions
              WHERE EndedAtUtc IS NULL
              ORDER BY StartedAtUtc, Id;
              """
            : """
              SELECT Id, Game, ExternalSessionId, StartedAtUtc, EndedAtUtc, DetectionSource
              FROM Sessions
              ORDER BY StartedAtUtc DESC, Id;
              """;

        var sessions = new List<SessionRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            sessions.Add(new SessionRecord(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                ParseDate(reader.GetString(3)),
                reader.IsDBNull(4) ? null : ParseDate(reader.GetString(4)))
            {
                DetectionSource = reader.GetString(5)
            });
        }

        return sessions;
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
