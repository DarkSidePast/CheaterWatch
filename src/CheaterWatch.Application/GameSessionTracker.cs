using CheaterWatch.Application.Models;
using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;

namespace CheaterWatch.Application;

public sealed class GameSessionTracker(ISessionRepository sessionRepository)
{
    private readonly Dictionary<SupportedGame, SessionRecord> _activeSessions = [];

    public IReadOnlyDictionary<SupportedGame, SessionRecord> ActiveSessions => _activeSessions;

    public async Task RecoverInterruptedSessionsAsync(
        DateTimeOffset recoveredAtUtc,
        CancellationToken cancellationToken = default)
    {
        var openSessions = await sessionRepository.GetOpenAsync(cancellationToken).ConfigureAwait(false);
        foreach (var session in openSessions)
        {
            var endedAtUtc = recoveredAtUtc < session.StartedAtUtc ? session.StartedAtUtc : recoveredAtUtc;
            await sessionRepository.EndAsync(session.Id, endedAtUtc, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task ReconcileAsync(
        IReadOnlyCollection<GameProcessInfo> processes,
        DateTimeOffset observedAtUtc,
        CancellationToken cancellationToken = default)
    {
        foreach (var game in Enum.GetValues<SupportedGame>())
        {
            var gameProcesses = processes.Where(process => process.Game == game).ToArray();
            if (gameProcesses.Length > 0)
            {
                if (!_activeSessions.ContainsKey(game))
                {
                    var session = new SessionRecord(
                        Guid.NewGuid(),
                        game switch
                        {
                            SupportedGame.Roblox => "Roblox",
                            SupportedGame.RainbowSixSiege => "Rainbow Six Siege",
                            _ => throw new ArgumentOutOfRangeException(nameof(game), game, null)
                        },
                        null,
                        gameProcesses.Min(process => process.StartedAtUtc),
                        null)
                    {
                        DetectionSource = "Windows process monitoring"
                    };
                    await sessionRepository.AddAsync(session, cancellationToken).ConfigureAwait(false);
                    _activeSessions.Add(game, session);
                }

                continue;
            }

            if (_activeSessions.TryGetValue(game, out var activeSession))
            {
                var endedAtUtc = observedAtUtc < activeSession.StartedAtUtc
                    ? activeSession.StartedAtUtc
                    : observedAtUtc;
                await sessionRepository.EndAsync(activeSession.Id, endedAtUtc, cancellationToken)
                    .ConfigureAwait(false);
                _activeSessions.Remove(game);
            }
        }
    }
}
