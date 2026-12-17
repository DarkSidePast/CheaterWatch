using System.Collections.ObjectModel;
using CheaterWatch.Application;
using CheaterWatch.Application.Models;
using CheaterWatch.Core.Models;
using Microsoft.Extensions.Logging;

namespace CheaterWatch.App.ViewModels;

public sealed class EvidenceViewModel(
    WorkspaceQueries workspaceQueries,
    ILogger<EvidenceViewModel> logger) : ObservableObject
{
    private bool _isLoading;
    private bool _hasLoaded;
    private string? _errorMessage;
    private bool _showFullEvidencePaths;

    public ObservableCollection<EvidenceRecord> EvidenceRecords { get; } = [];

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

    public bool ShowFullEvidencePaths
    {
        get => _showFullEvidencePaths;
        private set => SetProperty(ref _showFullEvidencePaths, value);
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (HasLoaded || IsLoading)
        {
            return;
        }

        IsLoading = true;
        ErrorMessage = null;
        HasLoaded = false;
        try
        {
            var library = await workspaceQueries.GetEvidenceLibraryAsync(cancellationToken);
            ApplyEvidenceLibrary(library);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to load evidence records");
            ErrorMessage = "Evidence could not be loaded. Check the local database and try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyEvidenceLibrary(EvidenceLibrary library)
    {
        EvidenceRecords.Clear();
        foreach (var record in library.Records)
        {
            EvidenceRecords.Add(record);
        }

        ShowFullEvidencePaths = library.ShowFullPaths;
        HasLoaded = true;
    }
}
