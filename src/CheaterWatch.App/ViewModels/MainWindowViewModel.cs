using System.Threading;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CheaterWatch.App.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly DashboardViewModel _dashboard;
    private readonly EvidenceViewModel _evidence;
    private readonly SessionsViewModel _sessions;
    private readonly SettingsViewModel _settings;
    private readonly CancellationToken _applicationStopping;
    private NavigationItem _selectedNavigation;
    private object _currentPage = null!;
    private string _pageTitle = string.Empty;
    private string _pageDescription = string.Empty;

    public MainWindowViewModel(
        DashboardViewModel dashboard,
        EvidenceViewModel evidence,
        SessionsViewModel sessions,
        SettingsViewModel settings,
        IHostApplicationLifetime applicationLifetime,
        ILogger<MainWindowViewModel> logger)
    {
        _dashboard = dashboard;
        _evidence = evidence;
        _sessions = sessions;
        _settings = settings;
        _applicationStopping = applicationLifetime.ApplicationStopping;

        NavigationItems =
        [
            new("Overview", "OV", "Workspace summary and record counts", _dashboard),
            new("Evidence", "EV", "Evidence records and metadata", _evidence),
            new("Sessions", "SE", "Recorded game sessions", _sessions),
            new("Observations", "OB", "Observations and assessment outcomes", new EmptyPageViewModel(
                "Observations",
                "Documented observations, kept separate from conclusions.",
                "No observations yet",
                "Observations and assessments will be available here when records have been added.")),
            new("Reports", "RE", "Review-ready summaries", new EmptyPageViewModel(
                "Reports",
                "Prepare clear summaries from reviewed workspace records.",
                "No reports available",
                "Reports can be prepared after evidence and assessment records exist.")),
            new("Settings", "ST", "Application preferences and local data", _settings)
        ];

        _selectedNavigation = NavigationItems[0];
        CurrentPage = _selectedNavigation.Page;
        PageTitle = _selectedNavigation.Title;
        PageDescription = _selectedNavigation.Description;
        logger.LogInformation("Main application shell initialized with {NavigationCount} pages", NavigationItems.Count);
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    public NavigationItem SelectedNavigation
    {
        get => _selectedNavigation;
        set
        {
            if (!SetProperty(ref _selectedNavigation, value))
            {
                return;
            }

            CurrentPage = value.Page;
            PageTitle = value.Title;
            PageDescription = value.Description;

            if (value.Page is EvidenceViewModel)
            {
                _ = _evidence.LoadAsync(_applicationStopping);
            }
            else if (value.Page is SessionsViewModel)
            {
                _ = _sessions.LoadAsync(_applicationStopping);
            }
        }
    }

    public object CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public string PageTitle
    {
        get => _pageTitle;
        private set => SetProperty(ref _pageTitle, value);
    }

    public string PageDescription
    {
        get => _pageDescription;
        private set => SetProperty(ref _pageDescription, value);
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _applicationStopping);

        await Task.WhenAll(
            _dashboard.LoadAsync(linkedCancellation.Token),
            _settings.LoadAsync(linkedCancellation.Token));
    }
}
