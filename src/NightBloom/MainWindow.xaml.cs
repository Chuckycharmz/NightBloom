using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NightBloom.Common;
using NightBloom.Interop;
using NightBloom.Localization;
using NightBloom.Models;
using NightBloom.Services;
using NightBloom.ViewModels;
using NightBloom.Views;
using Microsoft.Win32;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;

namespace NightBloom;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan ActivationRefreshInterval = TimeSpan.FromSeconds(4);

    private readonly ISettingsService _settingsService;
    private readonly IStartupService _startup;
    private readonly IDisplayService _displayService;
    private readonly IHdrService _hdr;
    private readonly IAppLogger _logger;
    private readonly GlobalHotkeyService _hotkey = new();
    private readonly DispatcherTimer _autoSave;
    private readonly DispatcherTimer _saveIndicatorReset;
    private readonly DispatcherTimer _displayChangeDebounce;

    private bool _allowClose;
    private bool _suspendAutoSave;
    private bool _restartMonitorOnSave;
    private bool _isRefreshing;
    private bool _isFileDragOver;
    private int _pageIndex;
    private DateTime _lastRefreshUtc = DateTime.MinValue;
    private string _statusMessage = Loc.T("Status.Ready");
    private StatusTone _statusTone = StatusTone.Neutral;
    private string? _saveIndicator;
    private string _hotkeyStatus = string.Empty;
    private StatusTone _hotkeyTone = StatusTone.Neutral;

    public MainWindow(AppSettings settings, ISettingsService settingsService, IStartupService startup,
        IDisplayService displayService, IHdrService hdr, IAppLogger logger)
    {
        Settings = settings;
        _settingsService = settingsService;
        _startup = startup;
        _displayService = displayService;
        _hdr = hdr;
        _logger = logger;
        WindowsText = $"Windows {hdr.WindowsVersion.Build}";

        RefreshCommand = new AsyncRelayCommand(_ => RefreshDisplaysAsync());
        ToggleHdrCommand = new AsyncRelayCommand(parameter => ToggleAsync(parameter as DisplayViewModel));
        ToggleDefaultCommand = new AsyncRelayCommand(_ => ToggleDefaultAsync());
        SetDefaultMonitorCommand = new RelayCommand(parameter => { if (parameter is DisplayViewModel display) Settings.DefaultMonitorId = display.Id; });
        IdentifyDisplaysCommand = new RelayCommand(_ => IdentifyDisplays(), _ => Displays.Count > 0);
        AddProfileCommand = new AsyncRelayCommand(_ => AddProfileAsync());
        EditProfileCommand = new RelayCommand(parameter => { if (parameter is GameProfile profile) EditProfile(profile); });
        DeleteProfileCommand = new RelayCommand(parameter => { if (parameter is GameProfile profile) DeleteProfile(profile); });
        OpenLogsCommand = new RelayCommand(_ => OpenLogs());
        CheckDisplaysCommand = new AsyncRelayCommand(_ => CheckDisplaysAsync());
        ResetSettingsCommand = new AsyncRelayCommand(_ => ResetSettingsAsync());
        DismissWarningCommand = new RelayCommand(_ => Settings.HideFlickerWarning = true);
        NavigateCommand = new RelayCommand(parameter =>
        {
            if (int.TryParse(parameter?.ToString(), out var index)) PageIndex = Math.Clamp(index, 0, 2);
        });

        _autoSave = new DispatcherTimer { Interval = AutoSaveDelay };
        _autoSave.Tick += OnAutoSaveTick;
        _saveIndicatorReset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _saveIndicatorReset.Tick += (_, _) => { _saveIndicatorReset.Stop(); SaveIndicator = null; };
        _displayChangeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _displayChangeDebounce.Tick += OnDisplayChangeSettled;

        InitializeComponent();
        DataContext = this;

        Settings.PropertyChanged += OnSettingsChanged;
        Settings.GameProfiles.CollectionChanged += OnProfilesCollectionChanged;
        foreach (var profile in Settings.GameProfiles) profile.PropertyChanged += OnProfileChanged;
        Displays.CollectionChanged += OnDisplaysCollectionChanged;
        Pages.SelectionChanged += OnPageChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Activated += OnActivated;
        StateChanged += OnStateChanged;
        Closing += OnClosing;
    }

    public AppSettings Settings { get; }
    public ObservableCollection<DisplayViewModel> Displays { get; } = [];
    public string ApiDescription => $"{WindowsText} · {DiagnosticService.ApiName(_hdr.SelectedApi)}";
    public string WindowsText { get; }
    public string VersionText => Loc.F("App.Version", AppVersion());
    public IReadOnlyList<LanguageOption> Languages => Loc.Languages;

    private static string AppVersion()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "1.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ToggleHdrCommand { get; }
    public AsyncRelayCommand ToggleDefaultCommand { get; }
    public RelayCommand SetDefaultMonitorCommand { get; }
    public RelayCommand IdentifyDisplaysCommand { get; }
    public AsyncRelayCommand AddProfileCommand { get; }
    public RelayCommand EditProfileCommand { get; }
    public RelayCommand DeleteProfileCommand { get; }
    public RelayCommand OpenLogsCommand { get; }
    public AsyncRelayCommand CheckDisplaysCommand { get; }
    public AsyncRelayCommand ResetSettingsCommand { get; }
    public RelayCommand DismissWarningCommand { get; }
    public RelayCommand NavigateCommand { get; }

    public int PageIndex { get => _pageIndex; set { if (_pageIndex == value) return; _pageIndex = value; OnPropertyChanged(); } }
    public string StatusMessage { get => _statusMessage; private set { _statusMessage = value; OnPropertyChanged(); } }
    public StatusTone StatusTone { get => _statusTone; private set { _statusTone = value; OnPropertyChanged(); } }
    public bool IsRefreshing { get => _isRefreshing; private set { _isRefreshing = value; OnPropertyChanged(); } }
    public bool IsFileDragOver { get => _isFileDragOver; private set { if (_isFileDragOver == value) return; _isFileDragOver = value; OnPropertyChanged(); } }
    public bool HasNoDisplays => Displays.Count == 0 && !IsRefreshing;
    public string? SaveIndicator { get => _saveIndicator; private set { _saveIndicator = value; OnPropertyChanged(); } }
    public string HotkeyStatus { get => _hotkeyStatus; private set { _hotkeyStatus = value; OnPropertyChanged(); } }
    public StatusTone HotkeyTone { get => _hotkeyTone; private set { _hotkeyTone = value; OnPropertyChanged(); } }

    public string HdrSummaryText => Displays.Count == 0 ? "—" : $"{Displays.Count(d => d.IsHdrEnabled)} / {Displays.Count}";
    public int ActiveProfileCount => Settings.GameProfiles.Count(p => p.IsEnabled);
    public string DefaultDisplayName => Displays.FirstOrDefault(d => d.IsDefault)?.FriendlyName ?? Loc.T("Summary.NoDisplay");

    public string RunningGameText
    {
        get
        {
            var running = Settings.GameProfiles
                .Where(p => p.IsEnabled && p.RuntimeStatus is GameRuntimeStatus.Running or GameRuntimeStatus.Inaccessible)
                .Select(p => p.DisplayName)
                .ToArray();
            return running.Length == 0 ? Loc.T("Summary.NoGame") : string.Join(", ", running);
        }
    }

    /// <summary>« HDR activé sur l'écran N » quand l'écran du jeu en cours est en HDR; vide sinon.</summary>
    public string RunningHdrText
    {
        get
        {
            var display = Settings.GameProfiles
                .Where(p => p.IsEnabled && p.RuntimeStatus == GameRuntimeStatus.Running)
                .Select(p => Displays.FirstOrDefault(d => string.Equals(d.Id, p.MonitorId, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(d => d is { IsHdrEnabled: true });
            return display is null ? string.Empty : Loc.F("Side.HdrOnDisplay", display.Number);
        }
    }

    public bool ShowFlickerWarning
    {
        get => !Settings.HideFlickerWarning;
        set => Settings.HideFlickerWarning = !value;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? QuitRequested;
    public event EventHandler? MonitorRestartRequested;
    public event EventHandler<HdrChangedEventArgs>? HdrChanged;

    public void AllowClose() { _allowClose = true; Close(); }

    public void ReleaseHotkey()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _hotkey.Dispose();
    }

    /// <summary>Enregistrement final avant l'arrêt: le minuteur d'auto-enregistrement n'aurait pas le temps de s'exécuter.</summary>
    public async Task PersistAsync()
    {
        _autoSave.Stop();
        CapturePlacement();
        await SaveAsync();
    }

    public void ActivateFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    public IReadOnlyList<DisplayInfo> CurrentDisplays() => Displays.Select(x => x.Model).ToArray();

    public Task RefreshDisplaysAsync() => RefreshDisplaysCoreAsync(quiet: false);

    /// <summary>Le mode discret sert aux relectures automatiques: seules les erreurs remontent dans la barre d'état.</summary>
    private async Task RefreshDisplaysCoreAsync(bool quiet)
    {
        if (quiet && IsRefreshing) return;
        IsRefreshing = true;
        OnPropertyChanged(nameof(HasNoDisplays));
        if (!quiet) SetStatus(Loc.T("Status.Detecting"), StatusTone.Neutral);
        try
        {
            var detected = await _displayService.GetDisplaysAsync();
            Merge(detected);
            EnsureDefaultMonitor(detected);
            _lastRefreshUtc = DateTime.UtcNow;
            if (!quiet)
            {
                SetStatus(detected.Count == 0
                    ? Loc.T("Status.NoDisplayDetected")
                    : Loc.F("Status.DisplaysDetected", detected.Count),
                    detected.Count == 0 ? StatusTone.Warning : StatusTone.Neutral);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’actualiser les écrans.", ex);
            SetStatus(Loc.T("Status.DetectionError"), StatusTone.Negative);
        }
        finally
        {
            IsRefreshing = false;
            OnPropertyChanged(nameof(HasNoDisplays));
        }
    }

    public async Task ToggleDefaultAsync()
    {
        if (Displays.Count == 0) await RefreshDisplaysAsync();
        var target = _displayService.SelectDisplay(CurrentDisplays(), Settings.DefaultMonitorId);
        var viewModel = target is null ? null : Displays.FirstOrDefault(x => x.Id == target.Id);
        if (viewModel is null) { SetStatus(Loc.T("Status.NoDisplayToControl"), StatusTone.Warning); return; }
        if (!viewModel.CanControlHdr) { SetStatus(Loc.F("Status.Blocked", viewModel.FriendlyName, viewModel.Model.BlockedReason), StatusTone.Warning); return; }
        await ChangeHdrAsync(viewModel, !viewModel.IsHdrEnabled);
    }

    /// <summary>Un moniteur par défaut vide laisserait la liste déroulante et le raccourci global sans cible visible.</summary>
    private void EnsureDefaultMonitor(IReadOnlyList<DisplayInfo> detected)
    {
        if (detected.Count == 0) return;
        var known = detected.Any(d => string.Equals(d.Id, Settings.DefaultMonitorId, StringComparison.OrdinalIgnoreCase));
        if (!known) Settings.DefaultMonitorId = _displayService.SelectDisplay(detected, null)?.Id;
        UpdateDefaultFlags();
    }

    private void UpdateDefaultFlags()
    {
        foreach (var display in Displays)
            display.IsDefault = string.Equals(display.Id, Settings.DefaultMonitorId, StringComparison.OrdinalIgnoreCase);
        OnPropertyChanged(nameof(DefaultDisplayName));
    }

    /// <summary>Met à jour les cartes existantes au lieu de vider la collection: pas de clignotement ni de perte de sélection.</summary>
    private void Merge(IReadOnlyList<DisplayInfo> detected)
    {
        for (var index = Displays.Count - 1; index >= 0; index--)
        {
            if (detected.All(d => !string.Equals(d.Id, Displays[index].Id, StringComparison.OrdinalIgnoreCase)))
                Displays.RemoveAt(index);
        }
        for (var index = 0; index < detected.Count; index++)
        {
            var model = detected[index];
            var existing = Displays.FirstOrDefault(x => string.Equals(x.Id, model.Id, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                Displays.Insert(Math.Min(index, Displays.Count), new DisplayViewModel(model));
                continue;
            }
            existing.Update(model);
            var currentIndex = Displays.IndexOf(existing);
            if (currentIndex != index) Displays.Move(currentIndex, index);
        }
        for (var index = 0; index < Displays.Count; index++) Displays[index].Number = index + 1;
        OnPropertyChanged(nameof(HdrSummaryText));
    }

    private async Task ToggleAsync(DisplayViewModel? display)
    {
        if (display is null) return;
        await ChangeHdrAsync(display, !display.IsHdrEnabled);
    }

    private async Task ChangeHdrAsync(DisplayViewModel display, bool enabled)
    {
        display.IsBusy = true;
        SetStatus(Loc.F(enabled ? "Status.Enabling" : "Status.Disabling", display.FriendlyName), StatusTone.Neutral);
        try
        {
            var result = await _hdr.SetStateAsync(display.Model, enabled);
            display.Update(display.Model with
            {
                HdrState = result.State,
                HdrCapability = result.Capability == HdrCapability.Unknown ? display.HdrCapability : result.Capability,
                BitsPerColorChannel = result.BitsPerColorChannel > 0 ? result.BitsPerColorChannel : display.Model.BitsPerColorChannel,
                ErrorMessage = result.Success ? null : result.Message
            });
            SetStatus(result.Success
                ? Loc.F("Status.HdrResult", display.FriendlyName, Loc.T(result.State == HdrState.Enabled ? "State.Enabled" : "State.Disabled"))
                : Loc.F("Status.HdrFailed", display.FriendlyName, result.Message, result.Win32Error),
                result.Success ? StatusTone.Positive : StatusTone.Negative);
            HdrChanged?.Invoke(this, new(display.Model, result, false));
        }
        catch (Exception ex)
        {
            _logger.LogError("Erreur pendant le changement HDR manuel.", ex);
            SetStatus(Loc.T("Status.Error"), StatusTone.Negative);
            display.Update(display.Model);
        }
        finally
        {
            display.IsBusy = false;
        }
    }

    private void IdentifyDisplays()
    {
        var targets = Displays
            .Select(display => (display.GdiDeviceName, Label: display.Number.ToString(System.Globalization.CultureInfo.CurrentCulture),
                Highlighted: display.IsDefault))
            .ToArray();
        DisplayIdentifier.ShowAll(targets, TimeSpan.FromSeconds(2.5));
    }

    private async Task AddProfileAsync()
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("Picker.Title"),
            Filter = Loc.T("Picker.Filter"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (picker.ShowDialog(this) != true) return;
        await AddProfileFromPathAsync(picker.FileName);
    }

    private async Task AddProfileFromPathAsync(string executablePath)
    {
        try
        {
            var fullPath = Path.GetFullPath(executablePath);
            PageIndex = 1;
            var existing = Settings.GameProfiles.FirstOrDefault(p => string.Equals(p.ExecutablePath, fullPath, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                SetStatus(Loc.F("Status.AlreadyConfigured", existing.DisplayName), StatusTone.Neutral);
                EditProfile(existing);
                return;
            }
            if (Displays.Count == 0) await RefreshDisplaysAsync();
            var defaultDisplay = _displayService.SelectDisplay(CurrentDisplays(), Settings.DefaultMonitorId);
            var profile = new GameProfile
            {
                DisplayName = Path.GetFileNameWithoutExtension(fullPath),
                ExecutablePath = fullPath,
                MonitorId = defaultDisplay?.Id ?? string.Empty
            };
            var dialog = new ProfileDialog(profile, CurrentDisplays(), isNew: true) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            Settings.GameProfiles.Add(profile);
            SetStatus(Loc.F("Status.ProfileAdded", profile.DisplayName), StatusTone.Positive);
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’ajouter le profil.", ex);
            SetStatus(Loc.T("Status.Error"), StatusTone.Negative);
        }
    }

    private void EditProfile(GameProfile profile)
    {
        try
        {
            var copy = new GameProfile
            {
                Id = profile.Id,
                DisplayName = profile.DisplayName,
                ExecutablePath = profile.ExecutablePath,
                MonitorId = profile.MonitorId,
                LaunchAction = profile.LaunchAction,
                RestoreOnExit = profile.RestoreOnExit,
                IsEnabled = profile.IsEnabled
            };
            var dialog = new ProfileDialog(copy, CurrentDisplays(), isNew: false) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            profile.DisplayName = copy.DisplayName;
            profile.ExecutablePath = copy.ExecutablePath;
            profile.MonitorId = copy.MonitorId;
            profile.LaunchAction = copy.LaunchAction;
            profile.RestoreOnExit = copy.RestoreOnExit;
            profile.IsEnabled = copy.IsEnabled;
            SetStatus(Loc.F("Status.ProfileUpdated", profile.DisplayName), StatusTone.Positive);
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible de modifier le profil.", ex);
            SetStatus(Loc.T("Status.Error"), StatusTone.Negative);
        }
    }

    private void DeleteProfile(GameProfile profile)
    {
        var name = profile.DisplayName;
        if (!ConfirmDialog.Ask(this, Loc.T("Confirm.DeleteTitle"),
                Loc.F("Confirm.DeleteText", name),
                Loc.T("Common.Delete"), destructive: true)) return;
        Settings.GameProfiles.Remove(profile);
        SetStatus(Loc.F("Status.ProfileDeleted", name), StatusTone.Neutral);
    }

    private async Task ResetSettingsAsync()
    {
        if (!ConfirmDialog.Ask(this, Loc.T("Confirm.ResetTitle"),
                Loc.T("Confirm.ResetText"),
                Loc.T("Settings.Reset"), destructive: true)) return;
        _suspendAutoSave = true;
        Settings.ResetToDefaults();
        _suspendAutoSave = false;
        OnPropertyChanged(nameof(ShowFlickerWarning));
        _restartMonitorOnSave = true;
        await SaveAsync();
        SetStatus(Loc.T("Status.SettingsReset"), StatusTone.Positive);
    }

    private void OpenLogs()
    {
        try
        {
            Directory.CreateDirectory(_logger.LogDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", _logger.LogDirectory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’ouvrir le dossier des journaux.", ex);
            SetStatus(Loc.T("Status.Error"), StatusTone.Negative);
        }
    }

    private async Task CheckDisplaysAsync()
    {
        await RefreshDisplaysAsync();
        ShowCapabilityReport();
    }

    /// <summary>Lecture seule : le bilan s'appuie sur la dernière détection, sans toucher au HDR.</summary>
    private void ShowCapabilityReport()
    {
        try
        {
            FirstRunDialog.ShowReport(this, HdrCapabilityReport.BuildCapabilityReport(CurrentDisplays()));
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’afficher la vérification HDR des écrans.", ex);
            SetStatus(Loc.T("Status.Error"), StatusTone.Negative);
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.HideFlickerWarning)) OnPropertyChanged(nameof(ShowFlickerWarning));
        if (e.PropertyName == nameof(AppSettings.GlobalHotkey)) RegisterHotkey();
        if (e.PropertyName == nameof(AppSettings.DefaultMonitorId)) UpdateDefaultFlags();
        if (e.PropertyName == nameof(AppSettings.Language)) ApplyLanguage();
        if (AppSettings.RequiresMonitorRestart(e.PropertyName)) _restartMonitorOnSave = true;
        ScheduleAutoSave();
    }

    /// <summary>Les textes DynamicResource suivent seuls; ceux calculés en code doivent être relus.</summary>
    private void ApplyLanguage()
    {
        Loc.Apply(Settings.Language);
        foreach (var display in Displays) display.Update(display.Model);
        // Recrée les cartes de jeux pour réévaluer convertisseurs et textes d'état.
        CollectionViewSource.GetDefaultView(Settings.GameProfiles).Refresh();
        RegisterHotkey();
        SetStatus(Loc.T("Status.Ready"), StatusTone.Neutral);
        OnPropertyChanged(string.Empty);
        _ = RefreshDisplaysCoreAsync(quiet: true);
    }

    private void OnDisplaysCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var display in e.OldItems?.OfType<DisplayViewModel>() ?? []) display.PropertyChanged -= OnDisplayChanged;
        foreach (var display in e.NewItems?.OfType<DisplayViewModel>() ?? []) display.PropertyChanged += OnDisplayChanged;
        IdentifyDisplaysCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(HdrSummaryText));
        OnPropertyChanged(nameof(DefaultDisplayName));
        OnPropertyChanged(nameof(RunningHdrText));
    }

    /// <summary>Clic sur un écran du mur : amène sa ligne à l'écran et y place le focus, sans rien basculer.</summary>
    private void OnWallScreenClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not DisplayViewModel display) return;
        if (DisplayList.ItemContainerGenerator.ContainerFromItem(display) is not ContentPresenter row) return;
        row.BringIntoView();
        var target = row.ContentTemplate?.FindName("HdrToggle", row) as UIElement;
        if (target is null || !target.IsEnabled || !target.IsVisible) target = row.ContentTemplate?.FindName("DefaultButton", row) as UIElement;
        target?.Focus();
    }

    private void OnDisplayChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DisplayViewModel.IsHdrEnabled)) { OnPropertyChanged(nameof(HdrSummaryText)); OnPropertyChanged(nameof(RunningHdrText)); }
        if (e.PropertyName == nameof(DisplayViewModel.Number)) OnPropertyChanged(nameof(RunningHdrText));
        if (e.PropertyName == nameof(DisplayViewModel.FriendlyName)) OnPropertyChanged(nameof(DefaultDisplayName));
    }

    private void OnProfilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var profile in e.OldItems?.OfType<GameProfile>() ?? []) profile.PropertyChanged -= OnProfileChanged;
        foreach (var profile in e.NewItems?.OfType<GameProfile>() ?? []) profile.PropertyChanged += OnProfileChanged;
        NotifyProfileSummary();
        ScheduleAutoSave();
    }

    /// <summary>L'état d'exécution est publié depuis le fil de surveillance: le résumé est recalculé sur le fil de l'interface.</summary>
    private void OnProfileChanged(object? sender, PropertyChangedEventArgs e)
    {
        Dispatcher.InvokeAsync(NotifyProfileSummary);
        if (!GameProfile.IsPersistedProperty(e.PropertyName)) return;
        Dispatcher.InvokeAsync(ScheduleAutoSave);
    }

    private void NotifyProfileSummary()
    {
        OnPropertyChanged(nameof(ActiveProfileCount));
        OnPropertyChanged(nameof(RunningGameText));
        OnPropertyChanged(nameof(RunningHdrText));
    }

    private void ScheduleAutoSave()
    {
        if (_suspendAutoSave) return;
        _autoSave.Stop();
        _autoSave.Start();
    }

    private async void OnAutoSaveTick(object? sender, EventArgs e)
    {
        _autoSave.Stop();
        await SaveAsync();
    }

    private async Task SaveAsync()
    {
        var clamped = Math.Clamp(Settings.GameDetectionIntervalSeconds, 1, 60);
        if (clamped != Settings.GameDetectionIntervalSeconds) Settings.GameDetectionIntervalSeconds = clamped;
        try
        {
            _startup.SetEnabled(Settings.StartWithWindows);
            await _settingsService.SaveAsync(Settings);
            if (_restartMonitorOnSave)
            {
                _restartMonitorOnSave = false;
                MonitorRestartRequested?.Invoke(this, EventArgs.Empty);
            }
            SaveIndicator = Loc.T("Settings.Saved");
            _saveIndicatorReset.Stop();
            _saveIndicatorReset.Start();
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’enregistrer les paramètres.", ex);
            SetStatus(Loc.T("Status.SaveFailed"), StatusTone.Negative);
        }
    }

    private void RegisterHotkey()
    {
        if (!IsLoaded) return;
        if (_hotkey.Register(this, Settings.GlobalHotkey, () => _ = ToggleDefaultAsync(), out var error))
        {
            HotkeyStatus = Loc.F("Hotkey.Active", Settings.GlobalHotkey);
            HotkeyTone = StatusTone.Positive;
            _logger.Info($"Raccourci global enregistré : {Settings.GlobalHotkey}.");
        }
        else
        {
            HotkeyStatus = error ?? Loc.T("Hotkey.Unavailable");
            HotkeyTone = StatusTone.Negative;
        }
    }

    private void SetStatus(string message, StatusTone tone)
    {
        StatusMessage = message;
        StatusTone = tone;
    }

    private void OnPageChanged(object sender, SelectionChangedEventArgs e)
    {
        // Les listes déroulantes des pages remontent aussi SelectionChanged.
        if (!ReferenceEquals(e.OriginalSource, Pages)) return;
        if (Pages.Template?.FindName("PART_SelectedContentHost", Pages) is not ContentPresenter host) return;
        var shift = new TranslateTransform(0, 10);
        host.RenderTransform = shift;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        host.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => { _displayChangeDebounce.Stop(); _displayChangeDebounce.Start(); });

    private async void OnDisplayChangeSettled(object? sender, EventArgs e)
    {
        _displayChangeDebounce.Stop();
        if (IsVisible) await RefreshDisplaysCoreAsync(quiet: true);
    }

    /// <summary>Le HDR a pu être changé depuis les Paramètres Windows pendant que la fenêtre était en arrière-plan.</summary>
    private async void OnActivated(object? sender, EventArgs e)
    {
        if (!IsLoaded || IsRefreshing || DateTime.UtcNow - _lastRefreshUtc < ActivationRefreshInterval) return;
        await RefreshDisplaysCoreAsync(quiet: true);
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        UpdateDragState(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        UpdateDragState(e);
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        IsFileDragOver = false;
    }

    protected override async void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        IsFileDragOver = false;
        var path = DroppedExecutable(e);
        if (path is null) return;
        e.Handled = true;
        Activate();
        await AddProfileFromPathAsync(path);
    }

    private void UpdateDragState(DragEventArgs e)
    {
        var accepted = DroppedExecutable(e) is not null;
        e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        IsFileDragOver = accepted;
        e.Handled = true;
    }

    private static string? DroppedExecutable(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return null;
        return files.FirstOrDefault(f => string.Equals(Path.GetExtension(f), ".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(f));
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        WindowTheme.EnableDarkTitleBar(this);
        RestorePlacement();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        RegisterHotkey();
        await RefreshDisplaysAsync();
        if (FirstRunCheck.TryBegin(Settings)) ShowCapabilityReport();
    }

    private void RestorePlacement()
    {
        var placement = Settings.Placement;
        if (placement is null || !placement.HasSize) return;
        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;
        if (placement.Left + 80 < virtualLeft || placement.Left > virtualRight - 80) return;
        if (placement.Top < virtualTop - 20 || placement.Top > virtualBottom - 80) return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = Math.Max(placement.Width, MinWidth);
        Height = Math.Max(placement.Height, MinHeight);
        if (placement.IsMaximized) WindowState = WindowState.Maximized;
    }

    private void CapturePlacement()
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        if (bounds.Width < MinWidth || bounds.Height < MinHeight) return;
        Settings.Placement = new WindowPlacement
        {
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            IsMaximized = WindowState == WindowState.Maximized
        };
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && Settings.MinimizeToTray) Hide();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        CapturePlacement();
        if (_allowClose)
        {
            _autoSave.Stop();
            ReleaseHotkey();
            return;
        }
        ScheduleAutoSave();
        if (Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            SetStatus(Loc.T("Status.StillRunning"), StatusTone.Neutral);
        }
        else
        {
            e.Cancel = true;
            QuitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}
