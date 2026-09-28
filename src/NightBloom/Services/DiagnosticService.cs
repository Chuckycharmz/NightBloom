using System.Text;
using System.Globalization;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed class DiagnosticService(IHdrService hdr, IDisplayService displays)
{
    public async Task<string> RunAsync(CancellationToken cancellationToken = default)
    {
        var output = new StringBuilder();
        output.AppendLine("NightBloom — diagnostic");
        AppendInvariant(output, $"Windows: {hdr.WindowsVersion}");
        AppendInvariant(output, $"API HDR sélectionnée: {ApiName(hdr.SelectedApi)}");
        output.AppendLine();
        try
        {
            var detected = await displays.GetDisplaysAsync(cancellationToken).ConfigureAwait(false);
            AppendInvariant(output, $"Moniteurs actifs: {detected.Count}");
            foreach (var display in detected)
            {
                AppendInvariant(output, $"- {display.FriendlyName}{(display.IsPrimary ? " (principal)" : string.Empty)}");
                AppendInvariant(output, $"  ID: {display.Id}");
                AppendInvariant(output, $"  Source: {display.GdiDeviceName}");
                AppendInvariant(output, $"  Compatibilité: {display.CapabilityText}");
                AppendInvariant(output, $"  État: {display.StateText}");
                if (!string.IsNullOrWhiteSpace(display.ErrorMessage)) AppendInvariant(output, $"  Erreur: {display.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            AppendInvariant(output, $"Erreur de découverte: {ex.Message}");
        }
        return output.ToString();
    }

    public static string ApiName(HdrApiKind api) => api == HdrApiKind.DedicatedHdrWindows1124H2
        ? "DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2 / DISPLAYCONFIG_SET_HDR_STATE"
        : "DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO / DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE (repli)";

    private static void AppendInvariant(StringBuilder output, FormattableString value) =>
        output.AppendLine(value.ToString(CultureInfo.InvariantCulture));
}
