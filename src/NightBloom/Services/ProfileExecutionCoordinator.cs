using NightBloom.Models;

namespace NightBloom.Services;

public sealed class ProfileExecutionCoordinator(IHdrService hdr, IDisplayService displays, IAppLogger logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, MonitorSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private long _sequence;

    public event EventHandler<HdrChangedEventArgs>? HdrChanged;

    public async Task GameStartedAsync(GameProfile profile, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var display = await ResolveDisplayAsync(profile.MonitorId, cancellationToken).ConfigureAwait(false);
            if (display is null) { logger.LogError($"Le moniteur du profil '{profile.DisplayName}' est débranché ou introuvable."); return; }

            if (!_sessions.TryGetValue(display.Id, out var session))
            {
                var initial = await hdr.GetStateAsync(display, cancellationToken).ConfigureAwait(false);
                session = new MonitorSession(display, initial.State);
                _sessions[display.Id] = session;
                logger.Info($"État HDR initial mémorisé pour '{display.FriendlyName}': {initial.State}.");
            }
            if (session.ActiveProfiles.ContainsKey(profile.Id)) return;
            session.Display = display;
            session.ActiveProfiles[profile.Id] = new ActiveProfile(profile, ++_sequence);
            session.RestoreRequested |= profile.RestoreOnExit;
            await ApplyEffectiveStateAsync(session, cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task GameStoppedAsync(GameProfile profile, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_sessions.TryGetValue(profile.MonitorId, out var session))
            {
                session = _sessions.Values.FirstOrDefault(s => s.ActiveProfiles.ContainsKey(profile.Id));
                if (session is null) return;
            }
            if (!session.ActiveProfiles.Remove(profile.Id)) return;

            var refreshed = await ResolveDisplayAsync(session.Display.Id, cancellationToken).ConfigureAwait(false);
            if (refreshed is null)
            {
                logger.LogError($"Restauration différée impossible: le moniteur '{session.Display.FriendlyName}' est débranché.");
                if (session.ActiveProfiles.Count == 0) _sessions.Remove(session.Display.Id);
                return;
            }
            session.Display = refreshed;
            if (session.ActiveProfiles.Count > 0)
            {
                await ApplyEffectiveStateAsync(session, cancellationToken).ConfigureAwait(false);
                return;
            }
            if (session.RestoreRequested && session.InitialState is HdrState.Enabled or HdrState.Disabled)
            {
                logger.Info($"Restauration HDR pour '{session.Display.FriendlyName}' vers {session.InitialState}.");
                await ApplyIfDifferentAsync(session.Display, session.InitialState == HdrState.Enabled, cancellationToken).ConfigureAwait(false);
            }
            _sessions.Remove(session.Display.Id);
        }
        finally { _gate.Release(); }
    }

    public async Task RestoreAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var session in _sessions.Values.ToArray())
            {
                if (!session.RestoreRequested || session.InitialState is not (HdrState.Enabled or HdrState.Disabled)) continue;
                var display = await ResolveDisplayAsync(session.Display.Id, cancellationToken).ConfigureAwait(false);
                if (display is not null) await ApplyIfDifferentAsync(display, session.InitialState == HdrState.Enabled, cancellationToken).ConfigureAwait(false);
            }
            _sessions.Clear();
        }
        finally { _gate.Release(); }
    }

    private async Task ApplyEffectiveStateAsync(MonitorSession session, CancellationToken cancellationToken)
    {
        var winner = session.ActiveProfiles.Values
            .Where(x => x.Profile.LaunchAction != GameHdrAction.NoChange)
            .OrderByDescending(x => x.Sequence)
            .FirstOrDefault();
        if (winner is null) return;
        await ApplyIfDifferentAsync(session.Display, winner.Profile.LaunchAction == GameHdrAction.Enable, cancellationToken).ConfigureAwait(false);
    }

    private async Task ApplyIfDifferentAsync(DisplayInfo display, bool enabled, CancellationToken cancellationToken)
    {
        var actual = await hdr.GetStateAsync(display, cancellationToken).ConfigureAwait(false);
        var desired = enabled ? HdrState.Enabled : HdrState.Disabled;
        if (actual.Success && actual.State == desired) return;
        var result = await hdr.SetStateAsync(display, enabled, cancellationToken).ConfigureAwait(false);
        if (!result.Success) logger.LogError($"Le changement automatique HDR a échoué sur '{display.FriendlyName}', code Win32={result.Win32Error}: {result.Message}");
        HdrChanged?.Invoke(this, new(display, result, true));
    }

    private async Task<DisplayInfo?> ResolveDisplayAsync(string id, CancellationToken cancellationToken)
    {
        var current = await displays.GetDisplaysAsync(cancellationToken).ConfigureAwait(false);
        return current.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class MonitorSession(DisplayInfo display, HdrState initialState)
    {
        public DisplayInfo Display { get; set; } = display;
        public HdrState InitialState { get; } = initialState;
        public bool RestoreRequested { get; set; }
        public Dictionary<Guid, ActiveProfile> ActiveProfiles { get; } = [];
    }
    private sealed record ActiveProfile(GameProfile Profile, long Sequence);
}

public sealed class HdrChangedEventArgs(DisplayInfo display, HdrOperationResult result, bool automatic) : EventArgs
{
    public DisplayInfo Display { get; } = display;
    public HdrOperationResult Result { get; } = result;
    public bool Automatic { get; } = automatic;
}
