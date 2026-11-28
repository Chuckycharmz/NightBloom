using System.Text;
using System.Globalization;
using NightBloom.Localization;
using NightBloom.Models;

namespace NightBloom.Services;

/// <summary>Rapport texte de « --diagnostic », rédigé dans la langue de l'interface.</summary>
public sealed class DiagnosticService(IHdrService hdr, IDisplayService displays)
{
    public async Task<string> RunAsync(CancellationToken cancellationToken = default)
    {
        var output = new StringBuilder();
        output.AppendLine(Loc.T("Diag.Title"));
        Line(output, "Diag.Windows", hdr.WindowsVersion);
        Line(output, "Diag.SelectedApi", ApiName(hdr.SelectedApi));
        output.AppendLine();
        try
        {
            var detected = await displays.GetDisplaysAsync(cancellationToken).ConfigureAwait(false);
            Line(output, "Diag.ActiveDisplays", detected.Count);
            foreach (var display in detected)
            {
                output.AppendLine(display.IsPrimary ? $"- {display.FriendlyName} {Loc.T("Diag.Primary")}" : $"- {display.FriendlyName}");
                Line(output, "Diag.Id", display.Id, indent: true);
                Line(output, "Diag.Source", display.GdiDeviceName, indent: true);
                Line(output, "Diag.Capability", display.CapabilityText, indent: true);
                Line(output, "Diag.State", display.StateText, indent: true);
                if (!string.IsNullOrWhiteSpace(display.ErrorMessage)) Line(output, "Diag.Error", display.ErrorMessage, indent: true);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Line(output, "Diag.DiscoveryError", ex.Message);
        }
        return output.ToString();
    }

    public static string ApiName(HdrApiKind api) => api == HdrApiKind.DedicatedHdrWindows1124H2
        ? "DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2 / DISPLAYCONFIG_SET_HDR_STATE"
        : $"DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO / DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE {Loc.T("Diag.Fallback")}";

    // Les valeurs techniques (version, nombres) restent au format invariant pour être comparables d'un poste à l'autre.
    private static void Line(StringBuilder output, string key, object? value, bool indent = false) =>
        output.AppendLine((indent ? "  " : string.Empty) + string.Format(CultureInfo.InvariantCulture, Loc.T(key), value));
}
