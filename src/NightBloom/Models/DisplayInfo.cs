using NightBloom.Localization;

namespace NightBloom.Models;

public enum StatusTone
{
    Neutral,
    Positive,
    Warning,
    Negative
}

public enum HdrCapability
{
    Unknown,
    Unsupported,
    Supported
}

public enum HdrState
{
    Unknown,
    Disabled,
    Enabled,
    AccessDenied,
    RemoteSessionUnavailable,
    Error
}

public enum HdrApiKind
{
    AdvancedColorLegacy,
    DedicatedHdrWindows1124H2
}

public sealed record DisplayInfo
{
    public required string Id { get; init; }
    public required string FriendlyName { get; init; }
    public required string DevicePath { get; init; }
    public required string GdiDeviceName { get; init; }
    public uint AdapterLowPart { get; init; }
    public int AdapterHighPart { get; init; }
    public uint TargetId { get; init; }
    public bool IsPrimary { get; init; }
    public HdrCapability HdrCapability { get; init; }
    public HdrState HdrState { get; init; }
    public HdrApiKind ApiKind { get; init; }
    public uint BitsPerColorChannel { get; init; }
    public int PixelWidth { get; init; }
    public int PixelHeight { get; init; }
    public double RefreshRateHz { get; init; }
    public string ConnectionText { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }

    public string ResolutionText => PixelWidth > 0 && PixelHeight > 0
        ? $"{PixelWidth} × {PixelHeight}"
        : string.Empty;

    /// <summary>Windows renvoie des cadences exactes comme 359,98 Hz; l'entier est ce que l'utilisateur reconnaît.</summary>
    public string RefreshRateText => RefreshRateHz >= 1
        ? $"{Math.Round(RefreshRateHz, MidpointRounding.AwayFromZero).ToString("0", System.Globalization.CultureInfo.CurrentCulture)} Hz"
        : string.Empty;

    public string CapabilityText => HdrCapability switch
    {
        HdrCapability.Supported => Loc.T("Capability.Supported"),
        HdrCapability.Unsupported => Loc.T("Capability.Unsupported"),
        _ => Loc.T("Capability.Unknown")
    };
    public string StateText => HdrState switch
    {
        HdrState.Enabled => Loc.T("State.Enabled"),
        HdrState.Disabled => Loc.T("State.Disabled"),
        HdrState.AccessDenied => Loc.T("State.AccessDenied"),
        HdrState.RemoteSessionUnavailable => Loc.T("State.Remote"),
        HdrState.Error => Loc.T("State.Error"),
        _ => Loc.T("State.Unknown")
    };
    public bool CanControlHdr => HdrCapability == HdrCapability.Supported && HdrState is HdrState.Enabled or HdrState.Disabled;
    public StatusTone Tone => HdrState switch
    {
        HdrState.Enabled => StatusTone.Positive,
        HdrState.Error => StatusTone.Negative,
        HdrState.AccessDenied or HdrState.RemoteSessionUnavailable => StatusTone.Warning,
        _ => StatusTone.Neutral
    };
    public string BlockedReason => HdrCapability switch
    {
        HdrCapability.Unsupported => Loc.T("Blocked.Unsupported"),
        _ => HdrState switch
        {
            HdrState.AccessDenied => Loc.T("Blocked.AccessDenied"),
            HdrState.RemoteSessionUnavailable => Loc.T("Blocked.Remote"),
            HdrState.Error => ErrorMessage ?? Loc.T("Blocked.ReadError"),
            _ => Loc.T("Blocked.Unavailable")
        }
    };
}

public sealed record HdrOperationResult(
    bool Success,
    HdrState State,
    HdrCapability Capability,
    HdrApiKind ApiKind,
    int Win32Error = 0,
    string? Message = null,
    uint BitsPerColorChannel = 0)
{
    public static HdrOperationResult Failed(HdrState state, HdrApiKind api, int error, string message) =>
        new(false, state, HdrCapability.Unknown, api, error, message);
}
