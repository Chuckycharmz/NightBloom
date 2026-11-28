using NightBloom.Models;

namespace NightBloom.Services;

public sealed record HdrCapabilityRow(string DisplayName, bool Supported, bool Enabled);

public enum HdrReportOutcome
{
    NoDisplay,
    NoneCompatible,
    SomeCompatible
}

/// <summary>Bilan HDR des écrans détectés, sans accès matériel : la découverte est faite par <see cref="IDisplayService"/>.</summary>
public static class HdrCapabilityReport
{
    public static IReadOnlyList<HdrCapabilityRow> BuildCapabilityReport(IEnumerable<DisplayInfo>? displays)
    {
        if (displays is null) return [];
        return displays
            .Where(display => display is not null)
            .Select(display =>
            {
                var enabled = display.HdrState == HdrState.Enabled;
                // Un HDR déjà actif prouve la compatibilité même si l'API de repli l'a mal qualifiée.
                var supported = display.HdrCapability == HdrCapability.Supported || enabled;
                return new HdrCapabilityRow(display.FriendlyName, supported, enabled);
            })
            .ToArray();
    }

    public static HdrReportOutcome Outcome(IReadOnlyCollection<HdrCapabilityRow>? rows) => rows switch
    {
        null or { Count: 0 } => HdrReportOutcome.NoDisplay,
        _ when rows.Any(row => row.Supported) => HdrReportOutcome.SomeCompatible,
        _ => HdrReportOutcome.NoneCompatible
    };
}

public static class FirstRunCheck
{
    /// <summary>Vrai une seule fois : marque aussitôt la vérification comme faite pour ne pas la réafficher.</summary>
    public static bool TryBegin(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.FirstRunCompleted) return false;
        settings.FirstRunCompleted = true;
        return true;
    }
}
