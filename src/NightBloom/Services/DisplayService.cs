using System.ComponentModel;
using System.Runtime.InteropServices;
using NightBloom.Interop;
using NightBloom.Localization;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed class DisplayService(IHdrService hdrService, IAppLogger logger) : IDisplayService
{
    private const DisplayConfigNative.QueryDisplayConfigFlags QueryFlags =
        DisplayConfigNative.QueryDisplayConfigFlags.OnlyActivePaths | DisplayConfigNative.QueryDisplayConfigFlags.VirtualModeAware;

    public async Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync(CancellationToken cancellationToken = default)
    {
        var paths = await Task.Run(QueryActivePaths, cancellationToken).ConfigureAwait(false);
        var screens = System.Windows.Forms.Screen.AllScreens;
        var displays = new List<DisplayInfo>(paths.Length);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = GetSourceName(path.SourceInfo.AdapterId, path.SourceInfo.Id);
            var target = GetTargetName(path.TargetInfo.AdapterId, path.TargetInfo.Id);
            var friendly = string.IsNullOrWhiteSpace(target.MonitorFriendlyDeviceName)
                ? Loc.F("Display.Fallback", path.TargetInfo.Id + 1)
                : target.MonitorFriendlyDeviceName;
            var devicePath = target.MonitorDevicePath ?? string.Empty;
            var stableId = string.IsNullOrWhiteSpace(devicePath)
                ? $"{path.TargetInfo.AdapterId.HighPart:X8}-{path.TargetInfo.AdapterId.LowPart:X8}-{path.TargetInfo.Id}"
                : devicePath;
            var gdiName = source.ViewGdiDeviceName ?? string.Empty;
            var bounds = screens.FirstOrDefault(s => string.Equals(s.DeviceName, gdiName, StringComparison.OrdinalIgnoreCase))?.Bounds;
            var skeleton = new DisplayInfo
            {
                Id = stableId,
                FriendlyName = friendly,
                DevicePath = devicePath,
                GdiDeviceName = gdiName,
                AdapterLowPart = path.TargetInfo.AdapterId.LowPart,
                AdapterHighPart = path.TargetInfo.AdapterId.HighPart,
                TargetId = path.TargetInfo.Id,
                IsPrimary = screens.Any(s => s.Primary && string.Equals(s.DeviceName, gdiName, StringComparison.OrdinalIgnoreCase)),
                PixelWidth = bounds?.Width ?? 0,
                PixelHeight = bounds?.Height ?? 0,
                RefreshRateHz = Hertz(path.TargetInfo.RefreshRate),
                ConnectionText = ConnectionName(path.TargetInfo.OutputTechnology),
                HdrCapability = HdrCapability.Unknown,
                HdrState = HdrState.Unknown,
                ApiKind = hdrService.SelectedApi
            };
            var hdr = await hdrService.GetStateAsync(skeleton, cancellationToken).ConfigureAwait(false);
            var display = skeleton with
            {
                HdrCapability = hdr.Capability,
                HdrState = hdr.State,
                ErrorMessage = hdr.Message,
                ApiKind = hdr.ApiKind,
                BitsPerColorChannel = hdr.BitsPerColorChannel
            };
            displays.Add(display);
            logger.Info($"Moniteur détecté: '{friendly}', principal={display.IsPrimary}, compatibilité={display.HdrCapability}, HDR={display.HdrState}, API={display.ApiKind}.");
        }
        return displays.OrderByDescending(x => x.IsPrimary).ThenBy(x => x.FriendlyName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static double Hertz(DisplayConfigNative.Rational rate) =>
        rate.Denominator == 0 ? 0 : Math.Round((double)rate.Numerator / rate.Denominator, 2);

    private static string ConnectionName(DisplayConfigNative.VideoOutputTechnology technology) => technology switch
    {
        DisplayConfigNative.VideoOutputTechnology.Hdmi => "HDMI",
        DisplayConfigNative.VideoOutputTechnology.DisplayPortExternal => "DisplayPort",
        DisplayConfigNative.VideoOutputTechnology.DisplayPortEmbedded => Loc.T("Connection.DisplayPortInternal"),
        DisplayConfigNative.VideoOutputTechnology.Dvi => "DVI",
        DisplayConfigNative.VideoOutputTechnology.Hd15 => "VGA",
        DisplayConfigNative.VideoOutputTechnology.Internal or DisplayConfigNative.VideoOutputTechnology.Lvds => Loc.T("Connection.Internal"),
        DisplayConfigNative.VideoOutputTechnology.Miracast => "Miracast",
        DisplayConfigNative.VideoOutputTechnology.IndirectWired or DisplayConfigNative.VideoOutputTechnology.IndirectVirtual => Loc.T("Connection.Virtual"),
        _ => string.Empty
    };

    public DisplayInfo? SelectDisplay(IEnumerable<DisplayInfo> displays, string? preferredId)
    {
        var list = displays.ToList();
        return (!string.IsNullOrWhiteSpace(preferredId) ? list.FirstOrDefault(x => string.Equals(x.Id, preferredId, StringComparison.OrdinalIgnoreCase)) : null)
            ?? list.FirstOrDefault(x => x.IsPrimary)
            ?? list.FirstOrDefault();
    }

    private static DisplayConfigNative.PathInfo[] QueryActivePaths()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = DisplayConfigNative.GetDisplayConfigBufferSizes(QueryFlags, out var pathCount, out var modeCount);
            if (result != 0) throw new Win32Exception(result, "GetDisplayConfigBufferSizes a échoué.");
            var paths = new DisplayConfigNative.PathInfo[pathCount];
            var modes = new DisplayConfigNative.ModeInfo[modeCount];
            result = DisplayConfigNative.QueryDisplayConfig(QueryFlags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (result == DisplayConfigNative.ErrorSuccess) return paths.Take((int)pathCount).ToArray();
            if (result != DisplayConfigNative.ErrorInsufficientBuffer) throw new Win32Exception(result, "QueryDisplayConfig a échoué.");
        }
        throw new Win32Exception(DisplayConfigNative.ErrorInsufficientBuffer, "La topologie d’affichage change trop rapidement.");
    }

    private static DisplayConfigNative.SourceDeviceName GetSourceName(DisplayConfigNative.Luid adapter, uint id)
    {
        var request = new DisplayConfigNative.SourceDeviceName
        {
            Header = new() { Type = DisplayConfigNative.DeviceInfoType.GetSourceName, Size = checked((uint)Marshal.SizeOf<DisplayConfigNative.SourceDeviceName>()), AdapterId = adapter, Id = id },
            ViewGdiDeviceName = string.Empty
        };
        var error = DisplayConfigNative.GetDeviceInfo(ref request);
        if (error != 0) throw new Win32Exception(error, "Impossible d’obtenir le nom source du moniteur.");
        return request;
    }

    private static DisplayConfigNative.TargetDeviceName GetTargetName(DisplayConfigNative.Luid adapter, uint id)
    {
        var request = new DisplayConfigNative.TargetDeviceName
        {
            Header = new() { Type = DisplayConfigNative.DeviceInfoType.GetTargetName, Size = checked((uint)Marshal.SizeOf<DisplayConfigNative.TargetDeviceName>()), AdapterId = adapter, Id = id },
            MonitorFriendlyDeviceName = string.Empty,
            MonitorDevicePath = string.Empty
        };
        var error = DisplayConfigNative.GetDeviceInfo(ref request);
        if (error != 0) throw new Win32Exception(error, "Impossible d’obtenir le nom cible du moniteur.");
        return request;
    }
}
