using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using NightBloom.Localization;

namespace NightBloom.Models;

public sealed class WindowPlacement
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool IsMaximized { get; set; }

    [JsonIgnore]
    public bool HasSize => Width >= 200 && Height >= 200;
}

public sealed class AppSettings : INotifyPropertyChanged
{
    private bool _startWithWindows;
    private bool _startMinimized;
    private bool _minimizeToTray = true;
    private bool _closeToTray = true;
    private bool _showNotifications = true;
    private int _gameDetectionIntervalSeconds = 3;
    private string _globalHotkey = "Ctrl+Shift+H";
    private string? _defaultMonitorId;
    private bool _hideFlickerWarning;
    private bool _firstRunCompleted;
    private string _language = Loc.WindowsLanguage();

    public int SchemaVersion { get; set; } = 3;
    public bool StartWithWindows { get => _startWithWindows; set => Set(ref _startWithWindows, value); }
    public bool StartMinimized { get => _startMinimized; set => Set(ref _startMinimized, value); }
    public bool MinimizeToTray { get => _minimizeToTray; set => Set(ref _minimizeToTray, value); }
    public bool CloseToTray { get => _closeToTray; set => Set(ref _closeToTray, value); }
    public bool ShowNotifications { get => _showNotifications; set => Set(ref _showNotifications, value); }
    public int GameDetectionIntervalSeconds { get => _gameDetectionIntervalSeconds; set => Set(ref _gameDetectionIntervalSeconds, value); }
    public string GlobalHotkey { get => _globalHotkey; set => Set(ref _globalHotkey, value); }
    public string? DefaultMonitorId { get => _defaultMonitorId; set => Set(ref _defaultMonitorId, value); }
    public bool HideFlickerWarning { get => _hideFlickerWarning; set => Set(ref _hideFlickerWarning, value); }
    /// <summary>Code de langue de l'interface (« fr » ou « en »); à défaut, celle de Windows.</summary>
    public string Language { get => _language; set => Set(ref _language, value); }
    /// <summary>La vérification HDR du premier lancement a déjà été présentée; conservé lors d'une réinitialisation.</summary>
    public bool FirstRunCompleted { get => _firstRunCompleted; set => Set(ref _firstRunCompleted, value); }
    public WindowPlacement? Placement { get; set; }
    public ObservableCollection<GameProfile> GameProfiles { get; set; } = [];

    /// <summary>Propriétés dont la modification impose de relancer la surveillance des jeux.</summary>
    public static bool RequiresMonitorRestart(string? propertyName) => propertyName is nameof(GameDetectionIntervalSeconds);

    public static AppSettings CreateDefault() => new();

    public void ResetToDefaults()
    {
        var defaults = CreateDefault();
        StartWithWindows = defaults.StartWithWindows;
        StartMinimized = defaults.StartMinimized;
        MinimizeToTray = defaults.MinimizeToTray;
        CloseToTray = defaults.CloseToTray;
        ShowNotifications = defaults.ShowNotifications;
        GameDetectionIntervalSeconds = defaults.GameDetectionIntervalSeconds;
        GlobalHotkey = defaults.GlobalHotkey;
        DefaultMonitorId = defaults.DefaultMonitorId;
        HideFlickerWarning = defaults.HideFlickerWarning;
        GameProfiles.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(propertyName));
    }
}
