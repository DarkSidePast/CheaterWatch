using CheaterWatch.Core.Models;

namespace CheaterWatch.Core.Abstractions;

public interface IEvidenceRepository
{
    Task<IReadOnlyList<EvidenceRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(EvidenceRecord evidence, CancellationToken cancellationToken = default);
}
