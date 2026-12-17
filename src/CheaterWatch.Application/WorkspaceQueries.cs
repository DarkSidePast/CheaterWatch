using CheaterWatch.Core.Abstractions;
using CheaterWatch.Application.Models;
using CheaterWatch.Core.Models;

namespace CheaterWatch.Application;

public sealed class WorkspaceQueries(
    IEvidenceRepository evidenceRepository,
    IAppSettingsStore settingsStore)
{
    public async Task<EvidenceLibrary> GetEvidenceLibraryAsync(
        CancellationToken cancellationToken = default)
    {
        var recordsTask = evidenceRepository.GetAllAsync(cancellationToken);
        var showPathsTask = settingsStore.GetBooleanAsync(
            AppSettingKeys.ShowFullEvidencePaths,
            defaultValue: false,
            cancellationToken);

        await Task.WhenAll(recordsTask, showPathsTask).ConfigureAwait(false);
        return new EvidenceLibrary(
            await recordsTask.ConfigureAwait(false),
            await showPathsTask.ConfigureAwait(false));
    }
}
