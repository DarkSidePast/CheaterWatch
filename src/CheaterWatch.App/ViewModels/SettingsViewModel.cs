using CheaterWatch.Core.Abstractions;
using CheaterWatch.Core.Models;
using CheaterWatch.Application;
using Microsoft.Extensions.Logging;

namespace CheaterWatch.App.ViewModels;

public sealed class SettingsViewModel(
    IAppSettingsStore settingsStore,
    GameMonitoringOptions monitoringOptions,
    RecordingOptions recordingOptions,
    ILogger<SettingsViewModel> logger) : ObservableObject
{
    private Task _pendingSave = Task.CompletedTask;
    private bool _isLoading;
    private bool _hasLoaded;
    private bool _showFullEvidencePaths;
    private bool _monitorRoblox;
    private bool _monitorRainbowSixSiege;
    private bool _recordRoblox = true;
    private bool _recordRainbowSixSiege = true;
    private string? _statusMessage;
    private bool _statusIsError;

    public bool HasLoaded
    {
        get => _hasLoaded;
        private set => SetProperty(ref _hasLoaded, value);
    }

    public bool ShowFullEvidencePaths
    {
        get => _showFullEvidencePaths;
        set
        {
            if (SetProperty(ref _showFullEvidencePaths, value) && !_isLoading)
            {
                StatusMessage = null;
                _pendingSave = SavePreferenceAsync(
                    _pendingSave,
                    AppSettingKeys.ShowFullEvidencePaths,
                    value);
            }
        }
    }

    public bool MonitorRoblox
    {
        get => _monitorRoblox;
        set
        {
            if (SetProperty(ref _monitorRoblox, value) && !_isLoading)
            {
                monitoringOptions.RobloxEnabled = value;
                StatusMessage = null;
                _pendingSave = SavePreferenceAsync(_pendingSave, AppSettingKeys.MonitorRoblox, value);
            }
        }
    }

    public bool MonitorRainbowSixSiege
    {
        get => _monitorRainbowSixSiege;
        set
        {
            if (SetProperty(ref _monitorRainbowSixSiege, value) && !_isLoading)
            {
                monitoringOptions.RainbowSixSiegeEnabled = value;
                StatusMessage = null;
                _pendingSave = SavePreferenceAsync(
                    _pendingSave,
                    AppSettingKeys.MonitorRainbowSixSiege,
                    value);
            }
        }
    }

    public bool RecordRoblox
    {
        get => _recordRoblox;
        set
        {
            if (SetProperty(ref _recordRoblox, value) && !_isLoading)
            {
                recordingOptions.RobloxEnabled = value;
                StatusMessage = null;
                _pendingSave = SavePreferenceAsync(_pendingSave, AppSettingKeys.RecordRoblox, value);
            }
        }
    }

    public bool RecordRainbowSixSiege
    {
        get => _recordRainbowSixSiege;
        set
        {
            if (SetProperty(ref _recordRainbowSixSiege, value) && !_isLoading)
            {
                recordingOptions.RainbowSixSiegeEnabled = value;
                StatusMessage = null;
                _pendingSave = SavePreferenceAsync(
                    _pendingSave,
                    AppSettingKeys.RecordRainbowSixSiege,
                    value);
            }
        }
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrEmpty(StatusMessage);

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => SetProperty(ref _statusIsError, value);
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (HasLoaded || _isLoading)
        {
            return;
        }

        _isLoading = true;
        try
        {
            ShowFullEvidencePaths = await settingsStore.GetBooleanAsync(
                AppSettingKeys.ShowFullEvidencePaths,
                defaultValue: false,
                cancellationToken);
            MonitorRoblox = await settingsStore.GetBooleanAsync(
                AppSettingKeys.MonitorRoblox,
                defaultValue: false,
                cancellationToken);
            MonitorRainbowSixSiege = await settingsStore.GetBooleanAsync(
                AppSettingKeys.MonitorRainbowSixSiege,
                defaultValue: false,
                cancellationToken);
            RecordRoblox = await settingsStore.GetBooleanAsync(
                AppSettingKeys.RecordRoblox,
                defaultValue: true,
                cancellationToken);
            RecordRainbowSixSiege = await settingsStore.GetBooleanAsync(
                AppSettingKeys.RecordRainbowSixSiege,
                defaultValue: true,
                cancellationToken);
            monitoringOptions.RobloxEnabled = MonitorRoblox;
            monitoringOptions.RainbowSixSiegeEnabled = MonitorRainbowSixSiege;
            recordingOptions.RobloxEnabled = RecordRoblox;
            recordingOptions.RainbowSixSiegeEnabled = RecordRainbowSixSiege;
            StatusMessage = null;
            StatusIsError = false;
            HasLoaded = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to load application settings");
            StatusMessage = "Settings could not be loaded. Changes may not be saved.";
            StatusIsError = true;
            HasLoaded = true;
        }
        finally
        {
            _isLoading = false;
        }
    }

    internal Task FlushPendingSaveAsync() => _pendingSave;

    private async Task SavePreferenceAsync(Task previousSave, string key, bool value)
    {
        try
        {
            await previousSave;
            await settingsStore.SetBooleanAsync(
                key,
                value);
            StatusMessage = "Preference saved on this device.";
            StatusIsError = false;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to save application settings");
            StatusMessage = "The preference could not be saved. Check the local database.";
            StatusIsError = true;
        }
    }
}
