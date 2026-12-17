using System.Windows.Threading;

namespace CheaterWatch.App.ViewModels;

public sealed class GameMonitorStatus(Dispatcher dispatcher) : ObservableObject
{
    private string _robloxStatus = "Monitoring disabled";
    private string _rainbowSixSiegeStatus = "Monitoring disabled";

    public string RobloxStatus
    {
        get => _robloxStatus;
        private set => SetProperty(ref _robloxStatus, value);
    }

    public string RainbowSixSiegeStatus
    {
        get => _rainbowSixSiegeStatus;
        private set => SetProperty(ref _rainbowSixSiegeStatus, value);
    }

    internal Task UpdateAsync(
        bool robloxEnabled,
        int robloxProcessCount,
        bool siegeEnabled,
        int siegeProcessCount) =>
        dispatcher.InvokeAsync(() =>
        {
            RobloxStatus = GetStatus(robloxEnabled, robloxProcessCount);
            RainbowSixSiegeStatus = GetStatus(siegeEnabled, siegeProcessCount);
        }).Task;

    internal Task SetErrorAsync() =>
        dispatcher.InvokeAsync(() =>
        {
            RobloxStatus = "Detection unavailable; see application log";
            RainbowSixSiegeStatus = "Detection unavailable; see application log";
        }).Task;

    private static string GetStatus(bool enabled, int processCount) =>
        !enabled
            ? "Monitoring disabled"
            : processCount == 0
                ? "No game process detected"
                : $"Game detected · {processCount} process{(processCount == 1 ? string.Empty : "es")}";
}
