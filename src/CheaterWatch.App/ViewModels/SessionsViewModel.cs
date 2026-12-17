using System.Collections.ObjectModel;
using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;
using Microsoft.Extensions.Logging;

namespace CheaterWatch.App.ViewModels;

public sealed class SessionsViewModel(
    ISessionRepository sessionRepository,
    GameMonitorStatus gameMonitorStatus,
    RecordingStatus recordingStatus,
    ILogger<SessionsViewModel> logger) : ObservableObject
{
    private bool _isLoading;
    private bool _hasLoaded;
    private string? _errorMessage;

    public ObservableCollection<SessionRecord> Sessions { get; } = [];

    public GameMonitorStatus GameMonitorStatus { get; } = gameMonitorStatus;
    public RecordingStatus RecordingStatus { get; } = recordingStatus;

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

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var sessions = await sessionRepository.GetAllAsync(cancellationToken);
            Sessions.Clear();
            foreach (var session in sessions)
            {
                Sessions.Add(session);
            }

            HasLoaded = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to load sessions");
            ErrorMessage = "Sessions could not be loaded. Check the local database and try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
