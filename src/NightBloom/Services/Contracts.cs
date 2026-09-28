using NightBloom.Models;

namespace NightBloom.Services;

public interface IHdrService
{
    HdrApiKind SelectedApi { get; }
    Version WindowsVersion { get; }
    Task<HdrOperationResult> GetStateAsync(DisplayInfo display, CancellationToken cancellationToken = default);
    Task<HdrOperationResult> SetStateAsync(DisplayInfo display, bool enabled, CancellationToken cancellationToken = default);
}

public interface IDisplayService
{
    Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync(CancellationToken cancellationToken = default);
    DisplayInfo? SelectDisplay(IEnumerable<DisplayInfo> displays, string? preferredId);
}

public interface IGameProcessMonitor : IAsyncDisposable
{
    event EventHandler<GameProcessChangedEventArgs>? ProcessChanged;
    Task StartAsync(IReadOnlyCollection<GameProfile> profiles, TimeSpan interval, CancellationToken cancellationToken);
    Task StopAsync();
}

public sealed class GameProcessChangedEventArgs(GameProfile profile, bool isRunning, bool pathWasInaccessible) : EventArgs
{
    public GameProfile Profile { get; } = profile;
    public bool IsRunning { get; } = isRunning;
    public bool PathWasInaccessible { get; } = pathWasInaccessible;
}

public interface ISettingsService
{
    string SettingsPath { get; }
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public interface IStartupService
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}

public interface IAppLogger
{
    string LogDirectory { get; }
    void Info(string message);
    void LogError(string message, Exception? exception = null);
}
