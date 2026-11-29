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
        ("Sondage ciblé des processus", WatchedProcessNamesAreFiltered),
        ("NewSettingsUseWindowsLanguage", NewSettingsUseWindowsLanguage),
        ("LegacySettingsKeepLanguage", LegacySettingsKeepLanguage),
        ("DictionariesHaveSameKeys", DictionariesHaveSameKeys),
        ("DiagnosticsFollowLanguage", DiagnosticsFollowLanguage),
        ("StartupPathUpdatedWhenMoved", StartupPathUpdatedWhenMoved),
        ("StartupRepairSkippedForDevBuilds", StartupRepairSkippedForDevBuilds),
        ("PortableExeInBinFolderIsRepaired", PortableExeInBinFolderIsRepaired),
        ("ReportListsEachDisplay", ReportListsEachDisplay),
        ("ReportHandlesNoCompatibleDisplay", ReportHandlesNoCompatibleDisplay),
        ("FirstRunShownOnlyOnce", FirstRunShownOnlyOnce),
        ("ExportLicensesRefusesOverwrite", ExportLicensesRefusesOverwrite),
        ("ScreenWallKeepsRealRatio", ScreenWallKeepsRealRatio)
    ];

    private static Task ScreenWallKeepsRealRatio()
    {
        Equal((168.0, 94.5), ScreenShape.Fit(ScreenShape.AspectRatio(2560, 1440), 168, 112));
        Equal((63.0, 112.0), ScreenShape.Fit(ScreenShape.AspectRatio(1440, 2560), 168, 112));
        Equal((168.0, 72.0), ScreenShape.Fit(ScreenShape.AspectRatio(3440, 1474), 168, 112));
        Equal(16.0 / 9.0, ScreenShape.AspectRatio(0, 1080));
        Equal((168.0, 94.5), ScreenShape.Fit(double.NaN, 168, 112));
        return Task.CompletedTask;
    }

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

    private static async Task NewSettingsUseWindowsLanguage()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await WithUiCulture("fr-CA", async () =>
            {
                Equal("fr", AppSettings.CreateDefault().Language);
                Equal("fr", (await new SettingsService(new TestLogger(), root).LoadAsync()).Language);
            });
            await WithUiCulture("en-US", () => { Equal("en", AppSettings.CreateDefault().Language); return Task.CompletedTask; });
            await WithUiCulture("de-DE", async () =>
            {
                Equal("en", AppSettings.CreateDefault().Language);
                Equal("en", (await new SettingsService(new TestLogger(), root).LoadAsync()).Language);
            });
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static async Task LegacySettingsKeepLanguage()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "settings.json");
        try
        {
            await WithUiCulture("fr-FR", async () =>
            {
                var service = new SettingsService(new TestLogger(), root);

                // Version 2.0.x : pas de champ de langue, champ inconnu d'une version future.
                await File.WriteAllTextAsync(path, """{"SchemaVersion":2,"GlobalHotkey":"Ctrl+Alt+K","GameDetectionIntervalSeconds":5,"FutureField":{"x":1},"GameProfiles":[]}""");
                var legacy = await service.LoadAsync();
                Equal("fr", legacy.Language);
                Equal("Ctrl+Alt+K", legacy.GlobalHotkey);
                Equal(5, legacy.GameDetectionIntervalSeconds);

                await File.WriteAllTextAsync(path, """{"Language":"en","GlobalHotkey":"Ctrl+Alt+L"}""");
                var chosen = await service.LoadAsync();
                Equal("en", chosen.Language);
                Equal("Ctrl+Alt+L", chosen.GlobalHotkey);

                await File.WriteAllTextAsync(path, """{"Language":"de"}""");
                Equal("fr", (await service.LoadAsync()).Language);

                await File.WriteAllTextAsync(path, "{ illisible");
                Equal("fr", (await service.LoadAsync()).Language);
            });
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static Task DictionariesHaveSameKeys()
    {
        var french = LoadDictionary("fr");
        var english = LoadDictionary("en");
        True(french.Count > 0 && english.Count > 0, "Dictionnaires vides.");
        var onlyFrench = french.Keys.Except(english.Keys).ToArray();
        var onlyEnglish = english.Keys.Except(french.Keys).ToArray();
        True(onlyFrench.Length == 0 && onlyEnglish.Length == 0,
            $"Clés désynchronisées. FR seulement : [{string.Join(", ", onlyFrench)}]; EN seulement : [{string.Join(", ", onlyEnglish)}].");
        var empty = french.Concat(english).Where(x => string.IsNullOrWhiteSpace(x.Value)).Select(x => x.Key).ToArray();
        True(empty.Length == 0, $"Valeurs vides : [{string.Join(", ", empty)}].");
        return Task.CompletedTask;
    }

    private static async Task DiagnosticsFollowLanguage()
    {
        var french = LoadDictionary("fr");
        var english = LoadDictionary("en");
        var display = Display("monitor-1", true);
        var diagnostic = new DiagnosticService(new FakeHdr(HdrState.Disabled), new FakeDisplays([display]));
        try
        {
            NightBloom.Localization.Loc.Load("fr", french);
            var frenchOutput = await diagnostic.RunAsync();
            NightBloom.Localization.Loc.Load("en", english);
            var englishOutput = await diagnostic.RunAsync();

            foreach (var key in new[] { "Diag.Title", "Diag.SelectedApi", "Diag.Primary", "Capability.Supported", "State.Disabled" })
            {
                True(frenchOutput.Contains(french[key].Split('{')[0], StringComparison.Ordinal), $"Sortie FR sans « {key} ».");
                True(englishOutput.Contains(english[key].Split('{')[0], StringComparison.Ordinal), $"Sortie EN sans « {key} ».");
            }
            True(!englishOutput.Contains("Moniteurs actifs", StringComparison.Ordinal) && !englishOutput.Contains("principal", StringComparison.Ordinal),
                "Le diagnostic anglais contient encore du français en dur.");
            True(!frenchOutput.Contains("Active monitors", StringComparison.Ordinal), "Le diagnostic français contient de l’anglais.");
        }
        finally { NightBloom.Localization.Loc.Load("en", english); }
    }

    private static Task StartupPathUpdatedWhenMoved()
    {
        const string newPath = @"D:\Apps\NightBloom\NightBloom.exe";
        var moved = new FakeRunKey();
        moved.Values["NightBloom"] = "\"C:\\Users\\me\\Downloads\\NightBloom.exe\" --minimized";
        var service = new StartupService(new TestLogger(), moved, newPath, isPortable: true);
        True(!service.IsEnabled(), "L’ancienne entrée ne devrait pas correspondre au nouvel emplacement.");
        True(service.RepairMovedEntry(), "L’entrée déplacée aurait dû être réécrite.");
        Equal($"\"{newPath}\" --minimized", moved.Values["NightBloom"]);
        True(service.IsEnabled(), "Le démarrage automatique doit rester actif après le déplacement.");
        True(!service.RepairMovedEntry(), "Une entrée déjà à jour ne doit pas être réécrite.");
        Equal(1, moved.WriteCount);

        var disabled = new FakeRunKey();
        True(!new StartupService(new TestLogger(), disabled, newPath, isPortable: true).RepairMovedEntry(), "Sans entrée, rien ne doit être créé.");
        Equal(0, disabled.Values.Count);
        return Task.CompletedTask;
    }

    private static Task ReportListsEachDisplay()
    {
        var on = Display("hdr-on", true) with { FriendlyName = "LG OLED", HdrState = HdrState.Enabled };
        var off = Display("hdr-off", false) with { FriendlyName = "Dell", HdrState = HdrState.Disabled };
        var sdr = Display("sdr", false) with { FriendlyName = "Bureau", HdrCapability = HdrCapability.Unsupported };
        var rows = HdrCapabilityReport.BuildCapabilityReport([on, off, sdr]);
        SequenceEqual(
            [new HdrCapabilityRow("LG OLED", true, true), new HdrCapabilityRow("Dell", true, false), new HdrCapabilityRow("Bureau", false, false)],
            rows);
        Equal(HdrReportOutcome.SomeCompatible, HdrCapabilityReport.Outcome(rows));
        Equal(2, rows.Count(r => r.Supported));
        return Task.CompletedTask;
    }

    private static Task ReportHandlesNoCompatibleDisplay()
    {
        var none = HdrCapabilityReport.BuildCapabilityReport([]);
        Equal(0, none.Count);
        Equal(HdrReportOutcome.NoDisplay, HdrCapabilityReport.Outcome(none));
        Equal(HdrReportOutcome.NoDisplay, HdrCapabilityReport.Outcome(HdrCapabilityReport.BuildCapabilityReport(null!)));

        var sdr = Display("sdr", true) with { HdrCapability = HdrCapability.Unsupported };
        var unknown = Display("remote", false) with { HdrCapability = HdrCapability.Unknown, HdrState = HdrState.RemoteSessionUnavailable };
        var rows = HdrCapabilityReport.BuildCapabilityReport([sdr, unknown]);
        Equal(2, rows.Count);
        True(rows.All(r => !r.Supported && !r.Enabled), "Aucun écran ne devrait être signalé compatible.");
        Equal(HdrReportOutcome.NoneCompatible, HdrCapabilityReport.Outcome(rows));
        return Task.CompletedTask;
    }

    private static async Task FirstRunShownOnlyOnce()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var service = new SettingsService(new TestLogger(), root);
            var settings = await service.LoadAsync();
            True(FirstRunCheck.TryBegin(settings), "La vérification doit s’afficher au premier lancement.");
            True(!FirstRunCheck.TryBegin(settings), "La vérification ne doit s’afficher qu’une fois.");
            await service.SaveAsync(settings);

            var reloaded = await service.LoadAsync();
            True(!FirstRunCheck.TryBegin(reloaded), "Le choix doit survivre à un redémarrage.");
            reloaded.ResetToDefaults();
            True(!FirstRunCheck.TryBegin(reloaded), "Réinitialiser les réglages ne doit pas réafficher la vérification.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static Task ExportLicensesRefusesOverwrite()
    {
        var root = Path.Combine(Path.GetTempPath(), "NightBloom.Tests", Guid.NewGuid().ToString("N"), "notices");
        try
        {
            var assembly = typeof(AppSettings).Assembly;
            var first = LicenseExporter.Export(assembly, root);
            True(first.Success, "La première exportation aurait dû réussir.");
            SequenceEqual(["COMPATIBILITY.txt", "Lucide-LICENSE.txt", "README-user.md", "THIRD-PARTY-NOTICES.txt"],
                Directory.GetFiles(root).Select(Path.GetFileName).Order(StringComparer.Ordinal).Select(x => x!));
            True(File.ReadAllText(Path.Combine(root, "Lucide-LICENSE.txt")).Contains("ISC License", StringComparison.Ordinal), "Licence Lucide absente.");

            File.WriteAllText(Path.Combine(root, "README-user.md"), "modifié par l’utilisateur");
            var second = LicenseExporter.Export(assembly, root);
            True(!second.Success && second.ExistingFile is not null, "La seconde exportation devait refuser d’écraser.");
            Equal("modifié par l’utilisateur", File.ReadAllText(Path.Combine(root, "README-user.md")));
            Equal(0, second.Files.Count);
        }
        finally
        {
            var parent = Path.GetDirectoryName(root)!;
            if (Directory.Exists(parent)) Directory.Delete(parent, true);
        }
        return Task.CompletedTask;
    }

    private static Task StartupRepairSkippedForDevBuilds()
    {
        const string installed = "\"C:\\Tools\\NightBloom\\NightBloom.exe\" --minimized";
        const string devExe = @"C:\dev\NightBloom\src\NightBloom\bin\Debug\net8.0-windows10.0.19041.0\NightBloom.exe";

        // L'assembly compilé par « dotnet build » (référencé par ces tests) ne porte pas le marqueur portable.
        True(!AppBuild.IsPortable(typeof(AppSettings).Assembly), "Une build dotnet build ne doit pas se déclarer portable.");

        var store = new FakeRunKey();
        store.Values["NightBloom"] = installed;
        store.Values["HDRGameSwitcher"] = "\"C:\\Old\\HDRGameSwitcher.exe\" --minimized";
        var dev = new StartupService(new TestLogger(), store, devExe, isPortable: false);
        True(!dev.RepairMovedEntry(), "Une build de développement ne doit pas réécrire l’entrée.");
        dev.MigrateLegacyEntry();
        dev.SetEnabled(false);
        Equal(installed, store.Values["NightBloom"]);
        True(store.Values.ContainsKey("HDRGameSwitcher"), "Une build de développement ne doit pas migrer l’ancienne entrée.");
        Equal(0, store.WriteCount);
        return Task.CompletedTask;
    }

    private static Task PortableExeInBinFolderIsRepaired()
    {
        const string installed = "\"C:\\Tools\\NightBloom\\NightBloom.exe\" --minimized";
        foreach (var path in new[] { @"C:\bin\NightBloom.exe", @"C:\Users\me\bin\NightBloom.exe", @"C:\Tools\bin\NightBloom.exe" })
        {
            var store = new FakeRunKey();
            store.Values["NightBloom"] = installed;
            True(new StartupService(new TestLogger(), store, path, isPortable: true).RepairMovedEntry(), $"L’EXE portable dans {path} doit réparer l’entrée.");
            Equal($"\"{path}\" --minimized", store.Values["NightBloom"]);
        }
        return Task.CompletedTask;
    }

    private static async Task WithUiCulture(string name, Func<Task> action)
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo(name);
        try { await action(); }
        finally { System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }

    private static Dictionary<string, string> LoadDictionary(string code)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Localization", $"Strings.{code}.xaml");
        var xaml = System.Xml.Linq.XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in System.Xml.Linq.XDocument.Load(path).Root!.Elements())
        {
            var key = element.Attribute(xaml + "Key")?.Value ?? throw new InvalidOperationException($"Entrée sans clé dans {path}.");
            if (!result.TryAdd(key, element.Value)) throw new InvalidOperationException($"Clé en double « {key} » dans {path}.");
        }
        return result;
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

    private sealed class FakeRunKey : IRunKeyStore
    {
        public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
        public int WriteCount { get; private set; }
        public string? Read(string name) => Values.TryGetValue(name, out var value) ? value : null;
        public void Write(string name, string value) { WriteCount++; Values[name] = value; }
        public void Delete(string name) => Values.Remove(name);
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
