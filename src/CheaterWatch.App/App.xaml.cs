using System.IO;
using System.Windows;
using System.Windows.Threading;
using CheaterWatch.Application;
using CheaterWatch.App.ViewModels;
using CheaterWatch.Core.Abstractions;
using CheaterWatch.Infrastructure.Persistence;
using CheaterWatch.Integrations.Roblox;
using CheaterWatch.Integrations.Siege;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WpfApplication = System.Windows.Application;

namespace CheaterWatch.App;

public partial class App : WpfApplication
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ILogger<App>? logger = null;

        try
        {
            var databasePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CheaterWatch",
                "cheaterwatch.db");

            _host = Host.CreateDefaultBuilder()
                .ConfigureServices(services =>
                {
                    services.AddSingleton(new SqliteDatabase(databasePath));
                    services.AddSingleton<IEvidenceRepository, SqliteEvidenceRepository>();
                    services.AddSingleton<IWorkspaceRepository, SqliteWorkspaceRepository>();
                    services.AddSingleton<IAppSettingsStore, SqliteAppSettingsStore>();
                    services.AddSingleton<ISessionRepository, SqliteSessionRepository>();

                    services.AddSingleton<WorkspaceQueries>();
                    services.AddSingleton<GameMonitoringOptions>();
                    services.AddSingleton<RecordingOptions>();
                    services.AddSingleton<GameSessionTracker>();
                    services.AddSingleton<IGameCaptureProvider, ScreenRecorderCaptureProvider>();
                    services.AddSingleton<IRecordingCoordinator>(provider =>
                        new RecordingCoordinator(
                            provider.GetRequiredService<IGameCaptureProvider>(),
                            provider.GetRequiredService<IEvidenceRepository>(),
                            provider.GetRequiredService<RecordingOptions>(),
                            Path.Combine(
                                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                "CheaterWatch",
                                "Evidence",
                                "Recordings")));
                    services.AddSingleton(_ => new GameMonitorStatus(Dispatcher.CurrentDispatcher));
                    services.AddSingleton(provider => new RecordingStatus(
                        Dispatcher.CurrentDispatcher,
                        provider.GetRequiredService<IRecordingCoordinator>(),
                        provider.GetRequiredService<ILogger<RecordingStatus>>()));
                    services.AddSingleton<IGameProcessClassifier, RobloxProcessClassifier>();
                    services.AddSingleton<IGameProcessClassifier, SiegeProcessClassifier>();
                    services.AddSingleton<DashboardViewModel>();
                    services.AddSingleton<EvidenceViewModel>();
                    services.AddSingleton<SessionsViewModel>();
                    services.AddSingleton<SettingsViewModel>();
                    services.AddSingleton<MainWindowViewModel>();
                    services.AddSingleton<MainWindow>();
                    services.AddHostedService<GameProcessMonitor>();
                })
                .Build();

            logger = _host.Services.GetRequiredService<ILogger<App>>();
            _ = _host.Services.GetRequiredService<RecordingStatus>();
            await _host.Services.GetRequiredService<SqliteDatabase>().InitializeAsync();
            await _host.Services.GetRequiredService<SettingsViewModel>().LoadAsync();
            await _host.StartAsync();

            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();
            logger.LogInformation("CheaterWatch started with local database at {DatabasePath}", databasePath);
        }
        catch (Exception exception)
        {
            logger?.LogCritical(exception, "CheaterWatch failed during startup");
            MessageBox.Show(
                $"CheaterWatch could not start.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "CheaterWatch startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            try
            {
                await _host.Services.GetRequiredService<SettingsViewModel>().FlushPendingSaveAsync();
                await _host.StopAsync(TimeSpan.FromMinutes(2));
            }
            catch (Exception exception)
            {
                _host.Services.GetRequiredService<ILogger<App>>()
                    .LogError(exception, "CheaterWatch encountered an error during shutdown");
            }
            finally
            {
                _host.Dispose();
            }
        }

        base.OnExit(e);
    }
}

