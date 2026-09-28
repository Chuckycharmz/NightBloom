using System.ComponentModel;
using System.Runtime.CompilerServices;
using NightBloom.Localization;

namespace NightBloom.Models;

public enum GameHdrAction
{
    Enable,
    Disable,
    NoChange
}

public enum GameRuntimeStatus
{
    Stopped,
    Running,
    Missing,
    Inaccessible
}

public sealed class GameProfile : INotifyPropertyChanged
{
    private string _displayName = string.Empty;
    private string _executablePath = string.Empty;
    private string _monitorId = string.Empty;
    private GameHdrAction _launchAction = GameHdrAction.Enable;
    private bool _restoreOnExit = true;
    private bool _isEnabled = true;
    private GameRuntimeStatus _runtimeStatus = GameRuntimeStatus.Stopped;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string DisplayName { get => _displayName; set => Set(ref _displayName, value); }
    public string ExecutablePath { get => _executablePath; set { if (Set(ref _executablePath, value)) OnPropertyChanged(nameof(ExecutableName)); } }
    public string MonitorId { get => _monitorId; set => Set(ref _monitorId, value); }
    public GameHdrAction LaunchAction { get => _launchAction; set { if (Set(ref _launchAction, value)) OnPropertyChanged(nameof(ActionText)); } }
    public bool RestoreOnExit { get => _restoreOnExit; set => Set(ref _restoreOnExit, value); }
    public bool IsEnabled { get => _isEnabled; set => Set(ref _isEnabled, value); }
    [System.Text.Json.Serialization.JsonIgnore]
    public GameRuntimeStatus RuntimeStatus { get => _runtimeStatus; set { if (Set(ref _runtimeStatus, value)) { OnPropertyChanged(nameof(RuntimeStatusText)); OnPropertyChanged(nameof(RuntimeTone)); } } }
    [System.Text.Json.Serialization.JsonIgnore]
    public string RuntimeStatusText => RuntimeStatus switch
    {
        GameRuntimeStatus.Running => Loc.T("Runtime.Running"),
        GameRuntimeStatus.Missing => Loc.T("Runtime.Missing"),
        GameRuntimeStatus.Inaccessible => Loc.T("Runtime.Inaccessible"),
        _ => Loc.T("Runtime.Stopped")
    };
    [System.Text.Json.Serialization.JsonIgnore]
    public StatusTone RuntimeTone => RuntimeStatus switch
    {
        GameRuntimeStatus.Running => StatusTone.Positive,
        GameRuntimeStatus.Missing => StatusTone.Negative,
        GameRuntimeStatus.Inaccessible => StatusTone.Warning,
        _ => StatusTone.Neutral
    };
    [System.Text.Json.Serialization.JsonIgnore]
    public string ExecutableName => string.IsNullOrWhiteSpace(_executablePath) ? "—" : Path.GetFileName(_executablePath);
    [System.Text.Json.Serialization.JsonIgnore]
    public string ActionText => LaunchAction switch
    {
        GameHdrAction.Enable => Loc.T("Action.Enable"),
        GameHdrAction.Disable => Loc.T("Action.Disable"),
        _ => Loc.T("Action.NoChange")
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Les états d'exécution changent à chaque sondage et ne doivent pas déclencher d'enregistrement.</summary>
    public static bool IsPersistedProperty(string? propertyName) =>
        propertyName is not (nameof(RuntimeStatus) or nameof(RuntimeStatusText) or nameof(RuntimeTone));

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}

public static class GameProfileValidator
{
    public static IReadOnlyList<string> Validate(GameProfile profile, bool requireExistingFile = true)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(profile.DisplayName)) errors.Add(Loc.T("Validation.NameRequired"));
        if (string.IsNullOrWhiteSpace(profile.ExecutablePath)) errors.Add(Loc.T("Validation.PathRequired"));
        else
        {
            if (!string.Equals(Path.GetExtension(profile.ExecutablePath), ".exe", StringComparison.OrdinalIgnoreCase))
                errors.Add(Loc.T("Validation.ExeExtension"));
            if (!Path.IsPathFullyQualified(profile.ExecutablePath)) errors.Add(Loc.T("Validation.PathAbsolute"));
            if (requireExistingFile && !File.Exists(profile.ExecutablePath)) errors.Add(Loc.T("Validation.FileMissing"));
        }
        if (string.IsNullOrWhiteSpace(profile.MonitorId)) errors.Add(Loc.T("Validation.MonitorRequired"));
        return errors;
    }
}
