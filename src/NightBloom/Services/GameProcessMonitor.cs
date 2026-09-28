using System.Diagnostics;
using NightBloom.Interop;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed record ProcessSnapshot(string Name, string? FullPath, bool PathAccessible);

public interface IProcessSnapshotProvider
{
    IReadOnlyList<ProcessSnapshot> Capture(IReadOnlyCollection<string> processNames);
}

public sealed class SystemProcessSnapshotProvider : IProcessSnapshotProvider
{
    public IReadOnlyList<ProcessSnapshot> Capture(IReadOnlyCollection<string> processNames)
    {
        if (processNames.Count == 0) return [];
        var snapshots = new List<ProcessSnapshot>(processNames.Count);
        foreach (var name in processNames)
        {
            Process[] matches;
            try { matches = Process.GetProcessesByName(name); }
            catch (InvalidOperationException) { continue; }
            foreach (var process in matches)
            {
                using (process)
                {
                    try
                    {
                        snapshots.Add(ProcessNative.TryGetImagePath(process.Id, out var path) && path is not null
                            ? new ProcessSnapshot(name, path, true)
                            : new ProcessSnapshot(name, null, false));
                    }
                    catch (InvalidOperationException)
                    {
                        // Le processus a pris fin pendant l'instantané.
                    }
                }
            }
        }
        return snapshots;
    }
}

public sealed class GameProcessMonitor(IProcessSnapshotProvider snapshots, IAppLogger logger) : IGameProcessMonitor
{
    private readonly Dictionary<Guid, bool> _running = [];
    private readonly Dictionary<Guid, GameProfile> _knownProfiles = [];
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private IReadOnlyCollection<GameProfile> _profiles = [];

    public event EventHandler<GameProcessChangedEventArgs>? ProcessChanged;

    public Task StartAsync(IReadOnlyCollection<GameProfile> profiles, TimeSpan interval, CancellationToken cancellationToken)
    {
        if (_loop is not null) throw new InvalidOperationException("La surveillance est déjà active.");
        _profiles = profiles;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loop = MonitorLoopAsync(interval < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : interval, _cts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;
        await _cts.CancelAsync().ConfigureAwait(false);
        try { if (_loop is not null) await _loop.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _loop = null;
    }

    public Task EvaluateOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Evaluate(snapshots.Capture(WatchedProcessNames()));
        return Task.CompletedTask;
    }

    private HashSet<string> WatchedProcessNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in _profiles)
        {
            if (!profile.IsEnabled || string.IsNullOrWhiteSpace(profile.ExecutablePath)) continue;
            var name = Path.GetFileNameWithoutExtension(profile.ExecutablePath);
            if (!string.IsNullOrEmpty(name)) names.Add(name);
        }
        return names;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task MonitorLoopAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        logger.Info($"Surveillance des jeux démarrée (intervalle {interval.TotalSeconds:0.#} s). ");
        using var timer = new PeriodicTimer(interval);
        do
        {
            try { await EvaluateOnceAsync(cancellationToken).ConfigureAwait(false); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError("Erreur pendant la surveillance des processus.", ex); }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
    }

    private void Evaluate(IReadOnlyList<ProcessSnapshot> processes)
    {
        var enabledProfiles = _profiles.Where(p => p.IsEnabled).ToArray();
        var nameUseCounts = enabledProfiles
            .Where(p => !string.IsNullOrWhiteSpace(p.ExecutablePath))
            .GroupBy(p => Path.GetFileNameWithoutExtension(p.ExecutablePath), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var currentIds = _profiles.Select(p => p.Id).ToHashSet();
        foreach (var removed in _knownProfiles.Where(pair => !currentIds.Contains(pair.Key)).ToArray())
        {
            if (_running.GetValueOrDefault(removed.Key))
            {
                logger.Info($"Profil supprimé pendant son exécution: '{removed.Value.DisplayName}'.");
                ProcessChanged?.Invoke(this, new(removed.Value, false, false));
            }
            _running.Remove(removed.Key);
            _knownProfiles.Remove(removed.Key);
        }

        foreach (var profile in _profiles)
        {
            _knownProfiles[profile.Id] = profile;
            if (!profile.IsEnabled)
            {
                SetState(profile, false, false, GameRuntimeStatus.Stopped);
                continue;
            }
            if (!File.Exists(profile.ExecutablePath))
            {
                SetState(profile, false, false, GameRuntimeStatus.Missing);
                continue;
            }
            var expectedName = Path.GetFileNameWithoutExtension(profile.ExecutablePath);
            var candidates = processes.Where(x => string.Equals(x.Name, expectedName, StringComparison.OrdinalIgnoreCase)).ToArray();
            var exact = candidates.Any(x => x.PathAccessible && string.Equals(x.FullPath, profile.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            var inaccessible = candidates.Any(x => !x.PathAccessible);
            var safeFallback = !exact && inaccessible && nameUseCounts.TryGetValue(expectedName, out var count) && count == 1;
            var isRunning = exact || safeFallback;
            var status = safeFallback ? GameRuntimeStatus.Inaccessible : isRunning ? GameRuntimeStatus.Running : inaccessible ? GameRuntimeStatus.Inaccessible : GameRuntimeStatus.Stopped;
            SetState(profile, isRunning, safeFallback, status);
        }
    }

    private void SetState(GameProfile profile, bool isRunning, bool inaccessibleFallback, GameRuntimeStatus status)
    {
        profile.RuntimeStatus = status;
        var wasRunning = _running.GetValueOrDefault(profile.Id);
        _running[profile.Id] = isRunning;
        if (wasRunning == isRunning) return;
        logger.Info($"Jeu '{profile.DisplayName}': {(isRunning ? "démarré" : "fermé")}{(inaccessibleFallback ? " (correspondance sûre par nom)" : string.Empty)}.");
        ProcessChanged?.Invoke(this, new(profile, isRunning, inaccessibleFallback));
    }
}
