using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using NightBloom.Localization;
using NightBloom.Models;
using NightBloom.Services;

namespace NightBloom;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = @"Local\NightBloom.SingleInstance";
    private const string ActivateEventName = @"Local\NightBloom.Activate";

    private readonly CancellationTokenSource _lifetime = new();
    private FileLogger? _logger;
    private GameProcessMonitor? _monitor;
    private ProfileExecutionCoordinator? _coordinator;
    private TrayIconService? _tray;
    private MainWindow? _window;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateSignal;
    private RegisteredWaitHandle? _activateRegistration;
    private bool _shuttingDown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Option cachée de vérification de build : écrit seulement « portable=true|false » dans le fichier indiqué.
        if (e.Args.Length > 0 && string.Equals(e.Args[0], "--startup-diagnostics", StringComparison.OrdinalIgnoreCase))
        {
            Shutdown(WriteStartupDiagnostics(e.Args));
            return;
        }
        // Langue de Windows d'abord : tout message affiché avant la lecture des réglages reste compréhensible.
        Loc.Apply(Loc.WindowsLanguage());
        AppPaths.MigrateLegacyData();
        _logger = new FileLogger();
        _logger.Info("Démarrage de NightBloom.");
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => _logger.LogError("Exception non gérée du domaine.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { _logger.LogError("Exception de tâche non observée.", args.Exception); args.SetObserved(); };

        try
        {
            // Des réglages illisibles donnent les valeurs par défaut, donc la langue de Windows.
            var settingsService = new SettingsService(_logger);
            var settings = await settingsService.LoadAsync(_lifetime.Token);
            Loc.Apply(settings.Language);

            if (e.Args.Length > 0 && string.Equals(e.Args[0], "--export-licenses", StringComparison.OrdinalIgnoreCase))
            {
                AttachParentConsole();
                Shutdown(ExportLicenses(e.Args));
                return;
            }

            var hdr = new HdrService(_logger);
            var displayService = new DisplayService(hdr, _logger);
            if (e.Args.Any(x => string.Equals(x, "--diagnostic", StringComparison.OrdinalIgnoreCase)))
            {
                AttachParentConsole();
                Console.WriteLine(await new DiagnosticService(hdr, displayService).RunAsync(_lifetime.Token));
                Shutdown(0);
                return;
            }

            var minimizedArgument = e.Args.Any(x => string.Equals(x, "--minimized", StringComparison.OrdinalIgnoreCase));
            if (!TryClaimSingleInstance(activateExisting: !minimizedArgument))
            {
                _logger.Info("NightBloom est déjà en cours d’exécution; l’instance existante a été activée.");
                Shutdown(0);
                return;
            }

            var startup = new StartupService(_logger);
            startup.MigrateLegacyEntry();
            startup.RepairMovedEntry();
            settings.StartWithWindows = startup.IsEnabled();
            _coordinator = new ProfileExecutionCoordinator(hdr, displayService, _logger);
            _coordinator.HdrChanged += OnAutomaticHdrChanged;
            _monitor = new GameProcessMonitor(new SystemProcessSnapshotProvider(), _logger);
            _monitor.ProcessChanged += OnGameProcessChanged;
            _window = new MainWindow(settings, settingsService, startup, displayService, hdr, _logger);
            _window.QuitRequested += async (_, _) => await ShutdownGracefullyAsync();
            _window.MonitorRestartRequested += async (_, _) => await RestartMonitorAsync(settings);
            _window.HdrChanged += (_, args) => _tray?.ShowHdrNotification(args.Display, args.Result);
            _tray = new TrayIconService(_window, displayService, hdr, settings, _logger, async () => await ShutdownGracefullyAsync());
            await _monitor.StartAsync(settings.GameProfiles, TimeSpan.FromSeconds(settings.GameDetectionIntervalSeconds), _lifetime.Token);

            if (!settings.StartMinimized && !minimizedArgument) _window.Show();
            else _window.Hide();
        }
        catch (Exception ex)
        {
            _logger.LogError("Échec du démarrage.", ex);
            System.Windows.MessageBox.Show($"{Loc.T("App.StartupFailed")}\n\n{Loc.T("App.SeeLogs")}",
                Loc.T("App.StartupErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async void OnGameProcessChanged(object? sender, GameProcessChangedEventArgs e)
    {
        if (_coordinator is null) return;
        try
        {
            if (e.IsRunning) await _coordinator.GameStartedAsync(e.Profile, _lifetime.Token);
            else await _coordinator.GameStoppedAsync(e.Profile, _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex) { _logger?.LogError($"Erreur de traitement du profil '{e.Profile.DisplayName}'.", ex); }
    }

    private async void OnAutomaticHdrChanged(object? sender, HdrChangedEventArgs e)
    {
        if (_shuttingDown) return;
        try
        {
            await Dispatcher.InvokeAsync(() => _tray?.ShowHdrNotification(e.Display, e.Result));
            if (_window?.IsVisible == true)
            {
                var refresh = Dispatcher.InvokeAsync(_window.RefreshDisplaysAsync);
                await refresh.Task.Unwrap();
            }
        }
        catch (Exception ex) { _logger?.LogError("Impossible d’actualiser l’interface après un changement HDR automatique.", ex); }
    }

    private async Task RestartMonitorAsync(AppSettings settings)
    {
        if (_monitor is null) return;
        await _monitor.StopAsync();
        await _monitor.StartAsync(settings.GameProfiles, TimeSpan.FromSeconds(settings.GameDetectionIntervalSeconds), _lifetime.Token);
    }

    private async Task ShutdownGracefullyAsync()
    {
        if (_shuttingDown) return;
        _shuttingDown = true;
        try
        {
            if (_monitor is not null) await _monitor.StopAsync();
            if (_window is not null) await _window.PersistAsync();
            if (_coordinator is not null) await _coordinator.RestoreAllAsync(CancellationToken.None);
        }
        catch (Exception ex) { _logger?.LogError("Erreur pendant la restauration de fermeture.", ex); }
        finally
        {
            _lifetime.Cancel();
            _tray?.Dispose();
            _window?.AllowClose();
            _logger?.Info("Fermeture de NightBloom.");
            Shutdown(0);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError("Exception WPF non gérée.", e.Exception);
        System.Windows.MessageBox.Show($"{Loc.T("App.Unexpected")}\n\n{Loc.T("App.SeeLogs")}", "NightBloom", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        try
        {
            _monitor?.StopAsync().GetAwaiter().GetResult();
            _coordinator?.RestoreAllAsync(CancellationToken.None).GetAwaiter().GetResult();
            _logger?.Info($"Fin de session Windows ({e.ReasonSessionEnding}); restauration terminée.");
        }
        catch (Exception ex) { _logger?.LogError("Échec de la restauration pendant la fin de session Windows.", ex); }
        _tray?.Dispose();
        _window?.ReleaseHotkey();
        base.OnSessionEnding(e);
    }

    /// <summary>Une seule instance par session: un second lancement réaffiche la fenêtre existante puis se ferme.</summary>
    private bool TryClaimSingleInstance(bool activateExisting)
    {
        var mutex = new Mutex(true, InstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            if (activateExisting && EventWaitHandle.TryOpenExisting(ActivateEventName, out var signal))
            {
                using (signal)
                {
                    // Le processus lancé par l'utilisateur cède son droit de premier plan à l'instance existante.
                    AllowSetForegroundWindow(AsfwAny);
                    signal.Set();
                }
            }
            return false;
        }

        _instanceMutex = mutex;
        _activateSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activateRegistration = ThreadPool.RegisterWaitForSingleObject(_activateSignal,
            (_, _) => Dispatcher.InvokeAsync(() => _window?.ActivateFromTray()), null, Timeout.Infinite, false);
        return true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activateRegistration?.Unregister(null);
        _activateSignal?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    /// <summary>« --export-licenses &lt;dossier&gt; » : 0 si exporté, 1 si refusé ou en échec, 2 si l'appel est mal formé.</summary>
    private int ExportLicenses(string[] args)
    {
        if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]))
        {
            Console.Error.WriteLine(Loc.T("Export.Usage"));
            return 2;
        }
        try
        {
            var result = LicenseExporter.Export(typeof(App).Assembly, args[1]);
            if (!result.Success)
            {
                Console.Error.WriteLine(Loc.F("Export.Exists", result.ExistingFile));
                return 1;
            }
            Console.WriteLine(Loc.F("Export.Done", result.Files.Count, Path.GetFullPath(args[1])));
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or InvalidOperationException or System.Security.SecurityException)
        {
            _logger?.LogError("Exportation des licences impossible.", ex);
            Console.Error.WriteLine($"{Loc.F("Export.Failed", args[1])} {Loc.T("App.SeeLogs")}");
            return 1;
        }
    }

    private static int WriteStartupDiagnostics(string[] args)
    {
        if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1])) return 2;
        try
        {
            File.WriteAllText(args[1], $"portable={(AppBuild.IsPortable() ? "true" : "false")}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or System.Security.SecurityException)
        {
            return 1;
        }
    }

    private static void AttachParentConsole()
    {
        if (!AttachConsole(0xFFFFFFFF)) return;
        try
        {
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }
        catch (IOException) { }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(uint processId);

    private const int AsfwAny = -1;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
