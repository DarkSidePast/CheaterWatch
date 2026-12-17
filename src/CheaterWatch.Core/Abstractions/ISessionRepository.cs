using CheaterWatch.Core.Models;

namespace CheaterWatch.Core.Abstractions;

public interface ISessionRepository
{
    Task<IReadOnlyList<SessionRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SessionRecord>> GetOpenAsync(CancellationToken cancellationToken = default);

    Task AddAsync(SessionRecord session, CancellationToken cancellationToken = default);

    Task<bool> EndAsync(
        Guid sessionId,
        DateTimeOffset endedAtUtc,
        CancellationToken cancellationToken = default);
}
