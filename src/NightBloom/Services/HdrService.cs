using System.ComponentModel;
using System.Runtime.InteropServices;
using NightBloom.Interop;
using NightBloom.Localization;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed class HdrService : IHdrService
{
    private const uint HdrSupportedBit = 1u << 4;
    private const uint HdrUserEnabledBit = 1u << 5;
    private const uint AdvancedSupportedBit = 1u << 0;
    private const uint AdvancedEnabledBit = 1u << 1;

    /// <summary>Relectures rapprochées puis espacées: Windows confirme souvent en moins de 100 ms.</summary>
    private static readonly int[] VerificationDelaysMs = [40, 80, 140, 240, 360, 500];

    private readonly IAppLogger _logger;

    public HdrService(IAppLogger logger)
    {
        _logger = logger;
        WindowsVersion = GetRealWindowsVersion();
        SelectedApi = WindowsVersion.Major >= 10 && WindowsVersion.Build >= 26100
            ? HdrApiKind.DedicatedHdrWindows1124H2
            : HdrApiKind.AdvancedColorLegacy;
        ValidateNativeLayouts();
    }

    public HdrApiKind SelectedApi { get; }
    public Version WindowsVersion { get; }

    public Task<HdrOperationResult> GetStateAsync(DisplayInfo display, CancellationToken cancellationToken = default) =>
        Task.Run(() => Query(display), cancellationToken);

    public async Task<HdrOperationResult> SetStateAsync(DisplayInfo display, bool enabled, CancellationToken cancellationToken = default)
    {
        if (IsRemoteSession())
            return HdrOperationResult.Failed(HdrState.RemoteSessionUnavailable, SelectedApi, 0, Loc.T("Hdr.RemoteSession"));

        _logger.Info($"Changement HDR demandé: écran '{display.FriendlyName}', état={(enabled ? "activé" : "désactivé")}, API={SelectedApi}.");
        var error = await Task.Run(() => SetNative(display, enabled), cancellationToken).ConfigureAwait(false);
        if (error != DisplayConfigNative.ErrorSuccess)
        {
            var state = error == DisplayConfigNative.ErrorAccessDenied ? HdrState.AccessDenied : HdrState.Error;
            var message = new Win32Exception(error).Message;
            _logger.LogError($"Échec DisplayConfigSetDeviceInfo, code Win32={error}: {message}");
            return HdrOperationResult.Failed(state, SelectedApi, error, message);
        }

        HdrOperationResult verified = HdrOperationResult.Failed(HdrState.Unknown, SelectedApi, 0, Loc.T("Hdr.Unverified"));
        foreach (var delay in VerificationDelaysMs)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            verified = await GetStateAsync(display, cancellationToken).ConfigureAwait(false);
            if (verified.Success && verified.State == (enabled ? HdrState.Enabled : HdrState.Disabled))
            {
                _logger.Info($"Changement HDR confirmé par Windows: écran '{display.FriendlyName}', {verified.State}.");
                return verified;
            }
        }

        var mismatch = Loc.F("Hdr.NotConfirmed", verified.State);
        _logger.LogError(mismatch);
        return verified with { Success = false, Message = mismatch };
    }

    private HdrOperationResult Query(DisplayInfo display)
    {
        if (IsRemoteSession())
            return HdrOperationResult.Failed(HdrState.RemoteSessionUnavailable, SelectedApi, 0, Loc.T("Hdr.RemoteQuery"));
        var adapter = new DisplayConfigNative.Luid { LowPart = display.AdapterLowPart, HighPart = display.AdapterHighPart };
        if (SelectedApi == HdrApiKind.DedicatedHdrWindows1124H2)
        {
            var request = new DisplayConfigNative.AdvancedColorInfo2
            {
                Header = Header(DisplayConfigNative.DeviceInfoType.GetAdvancedColorInfo2, Marshal.SizeOf<DisplayConfigNative.AdvancedColorInfo2>(), adapter, display.TargetId)
            };
            var error = DisplayConfigNative.GetDeviceInfo(ref request);
            if (error != 0) return ErrorResult(error);
            var supported = (request.Value & HdrSupportedBit) != 0;
            var enabled = (request.Value & HdrUserEnabledBit) != 0 && request.ActiveColorMode == DisplayConfigNative.AdvancedColorMode.Hdr;
            return new(true, supported ? (enabled ? HdrState.Enabled : HdrState.Disabled) : HdrState.Disabled,
                supported ? HdrCapability.Supported : HdrCapability.Unsupported, SelectedApi, 0, null, request.BitsPerColorChannel);
        }
        else
        {
            var request = new DisplayConfigNative.AdvancedColorInfo
            {
                Header = Header(DisplayConfigNative.DeviceInfoType.GetAdvancedColorInfo, Marshal.SizeOf<DisplayConfigNative.AdvancedColorInfo>(), adapter, display.TargetId)
            };
            var error = DisplayConfigNative.GetDeviceInfo(ref request);
            if (error != 0) return ErrorResult(error);
            var supported = (request.Value & AdvancedSupportedBit) != 0;
            var enabled = (request.Value & AdvancedEnabledBit) != 0;
            return new(true, supported ? (enabled ? HdrState.Enabled : HdrState.Disabled) : HdrState.Disabled,
                supported ? HdrCapability.Supported : HdrCapability.Unsupported, SelectedApi, 0, null, request.BitsPerColorChannel);
        }
    }

    private int SetNative(DisplayInfo display, bool enabled)
    {
        var adapter = new DisplayConfigNative.Luid { LowPart = display.AdapterLowPart, HighPart = display.AdapterHighPart };
        if (SelectedApi == HdrApiKind.DedicatedHdrWindows1124H2)
        {
            var request = new DisplayConfigNative.SetHdrState
            {
                Header = Header(DisplayConfigNative.DeviceInfoType.SetHdrState, Marshal.SizeOf<DisplayConfigNative.SetHdrState>(), adapter, display.TargetId),
                EnableHdr = enabled ? 1u : 0u
            };
            return DisplayConfigNative.SetDeviceInfo(ref request);
        }

        var legacy = new DisplayConfigNative.SetAdvancedColorState
        {
            Header = Header(DisplayConfigNative.DeviceInfoType.SetAdvancedColorState, Marshal.SizeOf<DisplayConfigNative.SetAdvancedColorState>(), adapter, display.TargetId),
            EnableAdvancedColor = enabled ? 1u : 0u
        };
        return DisplayConfigNative.SetDeviceInfo(ref legacy);
    }

    private HdrOperationResult ErrorResult(int error)
    {
        var state = error == DisplayConfigNative.ErrorAccessDenied ? HdrState.AccessDenied : HdrState.Error;
        var message = new Win32Exception(error).Message;
        _logger.LogError($"Échec DisplayConfigGetDeviceInfo, code Win32={error}: {message}");
        return HdrOperationResult.Failed(state, SelectedApi, error, message);
    }

    private static DisplayConfigNative.DeviceInfoHeader Header(DisplayConfigNative.DeviceInfoType type, int size, DisplayConfigNative.Luid adapter, uint id) =>
        new() { Type = type, Size = checked((uint)size), AdapterId = adapter, Id = id };

    private static bool IsRemoteSession() => DisplayConfigNative.GetSystemMetrics(DisplayConfigNative.SmRemoteSession) != 0;

    private static Version GetRealWindowsVersion()
    {
        var info = new DisplayConfigNative.RtlOsVersionInfo { Size = checked((uint)Marshal.SizeOf<DisplayConfigNative.RtlOsVersionInfo>()), ServicePack = string.Empty };
        return DisplayConfigNative.RtlGetVersion(ref info) == 0
            ? new Version((int)info.Major, (int)info.Minor, (int)info.Build)
            : Environment.OSVersion.Version;
    }

    private static void ValidateNativeLayouts()
    {
        var expected = new Dictionary<Type, int>
        {
            [typeof(DisplayConfigNative.DeviceInfoHeader)] = 20,
            [typeof(DisplayConfigNative.AdvancedColorInfo)] = 32,
            [typeof(DisplayConfigNative.AdvancedColorInfo2)] = 36,
            [typeof(DisplayConfigNative.SetHdrState)] = 24,
            [typeof(DisplayConfigNative.PathInfo)] = 72,
            [typeof(DisplayConfigNative.ModeInfo)] = 64
        };
        foreach (var pair in expected)
        {
            var actual = Marshal.SizeOf(pair.Key);
            if (actual != pair.Value) throw new TypeLoadException($"Taille P/Invoke incorrecte pour {pair.Key.Name}: {actual}, attendu {pair.Value}.");
        }
    }
}
