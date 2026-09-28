using NightBloom.Models;
using NightBloom.Services;

namespace NightBloom.Tests;

internal static class Program
{
    private static readonly List<(string Name, Func<Task> Test)> Tests =
    [
        ("Sérialisation des paramètres", SettingsRoundTrip),
        ("Validation des profils", ProfileValidation),
        ("Lancement, fermeture et restauration", LaunchExitRestoration),
        ("Restauration à l’arrêt de l’application", ApplicationExitRestoration),
        ("Profils simultanés", SimultaneousProfiles),
        ("Erreur du service HDR", HdrServiceError),
        ("Absence de changements répétés", NoRepeatedChanges),
        ("Sélection du moniteur", MonitorSelection),
        ("Détection de lancement et fermeture", ProcessTransitions),
        ("Correspondance de processus inaccessible", InaccessibleProcessFallback),
        ("Sondage ciblé des processus", WatchedProcessNamesAreFiltered)
    ];

    private static async Task<int> Main()
    {
        var failures = 0;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        foreach (var (name, test) in Tests)
        {
            try { await test(); Console.WriteLine($"[RÉUSSI] {name}"); }
            catch (Exception ex) { failures++; Console.WriteLine($"[ÉCHEC] {name}: {ex.Message}"); }
        }
        Console.WriteLine($"\n{Tests.Count - failures}/{Tests.Count} tests réussis.");
        return failures == 0 ? 0 : 1;
    }

    private static async Task SettingsRoundTrip()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var service = new SettingsService(new TestLogger(), root);
            var expected = new AppSettings { GlobalHotkey = "Ctrl+Alt+J", GameDetectionIntervalSeconds = 7, DefaultMonitorId = "monitor-2" };
            expected.GameProfiles.Add(Profile("Jeu test", "C:\\Games\\Test.exe", "monitor-2", GameHdrAction.Disable));
            await service.SaveAsync(expected);
            var actual = await service.LoadAsync();
            Equal("Ctrl+Alt+J", actual.GlobalHotkey);
            Equal(7, actual.GameDetectionIntervalSeconds);
            Equal("monitor-2", actual.GameProfiles.Single().MonitorId);
            Equal(GameHdrAction.Disable, actual.GameProfiles.Single().LaunchAction);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static Task ProfileValidation()
    {
        var invalid = Profile("", "relative.txt", "", GameHdrAction.Enable);
        True(GameProfileValidator.Validate(invalid, false).Count >= 3, "Le profil invalide aurait dû être rejeté.");
        var valid = Profile("Jeu", "C:\\Games\\Game.exe", "monitor-1", GameHdrAction.Enable);
        Equal(0, GameProfileValidator.Validate(valid, false).Count);
        return Task.CompletedTask;
    }

    private static async Task LaunchExitRestoration()
    {
        var fixture = Fixture(HdrState.Disabled);
        var profile = Profile("Jeu", "C:\\Game.exe", fixture.Display.Id, GameHdrAction.Enable);
        await fixture.Coordinator.GameStartedAsync(profile);
        Equal(HdrState.Enabled, fixture.Hdr.State);
        await fixture.Coordinator.GameStoppedAsync(profile);
        Equal(HdrState.Disabled, fixture.Hdr.State);
        Equal(2, fixture.Hdr.SetCount);
    }

    private static async Task SimultaneousProfiles()
    {
        var fixture = Fixture(HdrState.Disabled);
        var first = Profile("Premier", "C:\\First.exe", fixture.Display.Id, GameHdrAction.Enable);
        var second = Profile("Second", "C:\\Second.exe", fixture.Display.Id, GameHdrAction.Disable);
        await fixture.Coordinator.GameStartedAsync(first);
        await fixture.Coordinator.GameStartedAsync(second);
        Equal(HdrState.Disabled, fixture.Hdr.State);
        await fixture.Coordinator.GameStoppedAsync(second);
        Equal(HdrState.Enabled, fixture.Hdr.State);
        await fixture.Coordinator.GameStoppedAsync(first);
        Equal(HdrState.Disabled, fixture.Hdr.State);
    }

    private static async Task ApplicationExitRestoration()
    {
        var fixture = Fixture(HdrState.Disabled);
        var profile = Profile("Jeu actif", "C:\\Active.exe", fixture.Display.Id, GameHdrAction.Enable);
        await fixture.Coordinator.GameStartedAsync(profile);
        await fixture.Coordinator.RestoreAllAsync();
        Equal(HdrState.Disabled, fixture.Hdr.State);
        Equal(2, fixture.Hdr.SetCount);
    }

    private static async Task HdrServiceError()
    {
        var fixture = Fixture(HdrState.Disabled);
        fixture.Hdr.FailSet = true;
        var profile = Profile("Erreur", "C:\\Error.exe", fixture.Display.Id, GameHdrAction.Enable);
        await fixture.Coordinator.GameStartedAsync(profile);
        Equal(HdrState.Disabled, fixture.Hdr.State);
        Equal(1, fixture.Hdr.SetCount);
    }

    private static async Task NoRepeatedChanges()
    {
        var fixture = Fixture(HdrState.Disabled);
        var profile = Profile("Unique", "C:\\Unique.exe", fixture.Display.Id, GameHdrAction.Enable);
        await fixture.Coordinator.GameStartedAsync(profile);
        await fixture.Coordinator.GameStartedAsync(profile);
        Equal(1, fixture.Hdr.SetCount);
    }

    private static Task MonitorSelection()
    {
        var logger = new TestLogger();
        var hdr = new FakeHdr(HdrState.Disabled);
        var primary = Display("primary", true);
        var secondary = Display("secondary", false);
        var service = new FakeDisplays([secondary, primary]);
        Equal(primary.Id, service.SelectDisplay([secondary, primary], null)!.Id);
        Equal(secondary.Id, service.SelectDisplay([secondary, primary], secondary.Id)!.Id);
        Equal(primary.Id, service.SelectDisplay([secondary, primary], "absent")!.Id);
        _ = logger; _ = hdr;
        return Task.CompletedTask;
    }

    private static async Task ProcessTransitions()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var exe = Path.Combine(root, "MyGame.exe");
        await File.WriteAllBytesAsync(exe, []);
        try
        {
            var source = new FakeSnapshots();
            var profile = Profile("My Game", exe, "monitor", GameHdrAction.Enable);
            var monitor = new GameProcessMonitor(source, new TestLogger());
            var transitions = new List<bool>();
            monitor.ProcessChanged += (_, e) => transitions.Add(e.IsRunning);
            await monitor.StartAsync([profile], TimeSpan.FromHours(1), CancellationToken.None);
            source.Items = [new("MyGame", exe, true), new("MyGame", exe, true)];
            await monitor.EvaluateOnceAsync();
            await monitor.EvaluateOnceAsync();
            source.Items = [];
            await monitor.EvaluateOnceAsync();
            await monitor.StopAsync();
            SequenceEqual([true, false], transitions);
        }
        finally { Directory.Delete(root, true); }
    }

    private static async Task InaccessibleProcessFallback()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var exe = Path.Combine(root, "ProtectedGame.exe");
        await File.WriteAllBytesAsync(exe, []);
        try
        {
            var source = new FakeSnapshots { Items = [new("ProtectedGame", null, false)] };
            var profile = Profile("Protégé", exe, "monitor", GameHdrAction.Enable);
            var monitor = new GameProcessMonitor(source, new TestLogger());
            GameProcessChangedEventArgs? change = null;
            monitor.ProcessChanged += (_, e) => change = e;
            await monitor.StartAsync([profile], TimeSpan.FromHours(1), CancellationToken.None);
            await monitor.EvaluateOnceAsync();
            await monitor.StopAsync();
            True(change is { IsRunning: true, PathWasInaccessible: true }, "Le repli unique par nom n’a pas été appliqué.");
        }
        finally { Directory.Delete(root, true); }
    }

    private static async Task WatchedProcessNamesAreFiltered()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var active = Path.Combine(root, "Active.exe");
        var disabled = Path.Combine(root, "Disabled.exe");
        await File.WriteAllBytesAsync(active, []);
        await File.WriteAllBytesAsync(disabled, []);
        try
        {
            var source = new FakeSnapshots();
            var enabled = Profile("Actif", active, "monitor", GameHdrAction.Enable);
            var ignored = Profile("Inactif", disabled, "monitor", GameHdrAction.Enable);
            ignored.IsEnabled = false;
            var monitor = new GameProcessMonitor(source, new TestLogger());
            await monitor.StartAsync([enabled, ignored], TimeSpan.FromHours(1), CancellationToken.None);
            await monitor.EvaluateOnceAsync();
            await monitor.StopAsync();
            SequenceEqual(["Active"], source.LastRequestedNames);
        }
        finally { Directory.Delete(root, true); }
    }

    private static (ProfileExecutionCoordinator Coordinator, FakeHdr Hdr, DisplayInfo Display) Fixture(HdrState state)
    {
        var display = Display("monitor-1", true);
        var hdr = new FakeHdr(state);
        var coordinator = new ProfileExecutionCoordinator(hdr, new FakeDisplays([display]), new TestLogger());
        return (coordinator, hdr, display);
    }

    private static DisplayInfo Display(string id, bool primary) => new()
    {
        Id = id, FriendlyName = id, DevicePath = id, GdiDeviceName = "DISPLAY1", IsPrimary = primary,
        HdrCapability = HdrCapability.Supported, HdrState = HdrState.Disabled, ApiKind = HdrApiKind.DedicatedHdrWindows1124H2
    };

    private static GameProfile Profile(string name, string path, string monitor, GameHdrAction action) => new()
    {
        DisplayName = name, ExecutablePath = path, MonitorId = monitor, LaunchAction = action, RestoreOnExit = true, IsEnabled = true
    };

    private static void True(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Equal<T>(T expected, T actual) where T : notnull { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"Attendu: {expected}; obtenu: {actual}."); }
    private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual) where T : notnull
    {
        if (!expected.SequenceEqual(actual)) throw new InvalidOperationException($"Séquence attendue: [{string.Join(',', expected)}]; obtenue: [{string.Join(',', actual)}].");
    }

    private sealed class TestLogger : IAppLogger
    {
        public string LogDirectory => Path.GetTempPath();
        public void Info(string message) { }
        public void LogError(string message, Exception? exception = null) { }
    }

    private sealed class FakeHdr(HdrState initial) : IHdrService
    {
        public HdrState State { get; private set; } = initial;
        public int SetCount { get; private set; }
        public bool FailSet { get; set; }
        public HdrApiKind SelectedApi => HdrApiKind.DedicatedHdrWindows1124H2;
        public Version WindowsVersion => new(10, 0, 26100);
        public Task<HdrOperationResult> GetStateAsync(DisplayInfo display, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HdrOperationResult(true, State, HdrCapability.Supported, SelectedApi));
        public Task<HdrOperationResult> SetStateAsync(DisplayInfo display, bool enabled, CancellationToken cancellationToken = default)
        {
            SetCount++;
            if (FailSet) return Task.FromResult(HdrOperationResult.Failed(HdrState.Error, SelectedApi, 50, "Erreur simulée"));
            State = enabled ? HdrState.Enabled : HdrState.Disabled;
            return Task.FromResult(new HdrOperationResult(true, State, HdrCapability.Supported, SelectedApi));
        }
    }

    private sealed class FakeDisplays(IReadOnlyList<DisplayInfo> items) : IDisplayService
    {
        public Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync(CancellationToken cancellationToken = default) => Task.FromResult(items);
        public DisplayInfo? SelectDisplay(IEnumerable<DisplayInfo> displays, string? preferredId)
        {
            var list = displays.ToList();
            return list.FirstOrDefault(x => string.Equals(x.Id, preferredId, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault(x => x.IsPrimary) ?? list.FirstOrDefault();
        }
    }

    private sealed class FakeSnapshots : IProcessSnapshotProvider
    {
        public IReadOnlyList<ProcessSnapshot> Items { get; set; } = [];
        public IReadOnlyCollection<string> LastRequestedNames { get; private set; } = [];
        public IReadOnlyList<ProcessSnapshot> Capture(IReadOnlyCollection<string> processNames)
        {
            LastRequestedNames = processNames;
            return Items;
        }
    }
}
