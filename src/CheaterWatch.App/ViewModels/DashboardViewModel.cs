using CheaterWatch.Application;
using CheaterWatch.Core.Abstractions;
using Microsoft.Extensions.Logging;

namespace CheaterWatch.App.ViewModels;

public sealed class DashboardViewModel(
    IWorkspaceRepository workspaceRepository,
    GameMonitorStatus gameMonitorStatus,
    RecordingStatus recordingStatus,
    ILogger<DashboardViewModel> logger) : ObservableObject
{
    private bool _isLoading;
    private bool _hasLoaded;
    private string? _errorMessage;
    private long _evidenceCount;
    private long _sessionCount;
    private long _observationCount;

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool HasLoaded
    {
        get => _hasLoaded;
        private set => SetProperty(ref _hasLoaded, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public long EvidenceCount
    {
        get => _evidenceCount;
        private set => SetProperty(ref _evidenceCount, value);
    }

    public long SessionCount
    {
        get => _sessionCount;
        private set => SetProperty(ref _sessionCount, value);
    }

    public long ObservationCount
    {
        get => _observationCount;
        private set => SetProperty(ref _observationCount, value);
    }

    public GameMonitorStatus GameMonitorStatus { get; } = gameMonitorStatus;
    public RecordingStatus RecordingStatus { get; } = recordingStatus;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        ErrorMessage = null;
        HasLoaded = false;
        try
        {
            var overview = await workspaceRepository.GetOverviewAsync(cancellationToken);
            EvidenceCount = overview.EvidenceCount;
            SessionCount = overview.SessionCount;
            ObservationCount = overview.ObservationCount;
            HasLoaded = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to load the workspace overview");
            ErrorMessage = "The workspace overview could not be loaded. Check the local database and try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
