using System.Runtime.InteropServices;

namespace NightBloom.Interop;

internal static class DisplayConfigNative
{
    internal const int ErrorSuccess = 0;
    internal const int ErrorAccessDenied = 5;
    internal const int ErrorInvalidParameter = 87;
    internal const int ErrorInsufficientBuffer = 122;
    internal const int SmRemoteSession = 0x1000;

    [Flags]
    internal enum QueryDisplayConfigFlags : uint
    {
        OnlyActivePaths = 0x00000002,
        VirtualModeAware = 0x00000010
    }

    internal enum DeviceInfoType : uint
    {
        GetSourceName = 1,
        GetTargetName = 2,
        GetAdvancedColorInfo = 9,
        SetAdvancedColorState = 10,
        GetAdvancedColorInfo2 = 15,
        SetHdrState = 16
    }

    internal enum ModeInfoType : uint { Source = 1, Target = 2, DesktopImage = 3 }
    internal enum PixelFormat : uint { EightBpp = 1, SixteenBpp = 2, TwentyFourBpp = 3, ThirtyTwoBpp = 4, Nongdi = 5 }
    internal enum VideoOutputTechnology : uint
    {
        Hd15 = 0,
        SVideo = 1,
        CompositeVideo = 2,
        ComponentVideo = 3,
        Dvi = 4,
        Hdmi = 5,
        Lvds = 6,
        DJpn = 8,
        Sdi = 9,
        DisplayPortExternal = 10,
        DisplayPortEmbedded = 11,
        UdiExternal = 12,
        UdiEmbedded = 13,
        SdtvDongle = 14,
        Miracast = 15,
        IndirectWired = 16,
        IndirectVirtual = 17,
        Internal = 0x80000000,
        Other = 0xFFFFFFFF
    }
    internal enum Rotation : uint { Identity = 1, Rotate90 = 2, Rotate180 = 3, Rotate270 = 4 }
    internal enum Scaling : uint { Identity = 1, Centered = 2, Stretched = 3, AspectRatioCenteredMax = 4, Custom = 5, Preferred = 128 }
    internal enum ScanLineOrdering : uint { Unspecified = 0, Progressive = 1, InterlacedUpperFieldFirst = 2, InterlacedLowerFieldFirst = 3 }
    internal enum ColorEncoding : uint { Rgb = 0, YCbCr444 = 1, YCbCr422 = 2, YCbCr420 = 3, Intensity = 4 }
    internal enum AdvancedColorMode : uint { Sdr = 0, Wcg = 1, Hdr = 2 }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Luid { internal uint LowPart; internal int HighPart; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rational { internal uint Numerator; internal uint Denominator; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Region2D { internal uint Cx; internal uint Cy; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PointL { internal int X; internal int Y; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VideoSignalInfo
    {
        internal ulong PixelRate;
        internal Rational HSyncFreq;
        internal Rational VSyncFreq;
        internal Region2D ActiveSize;
        internal Region2D TotalSize;
        internal uint VideoStandard;
        internal ScanLineOrdering ScanLineOrdering;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TargetMode { internal VideoSignalInfo TargetVideoSignalInfo; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SourceMode
    {
        internal uint Width;
        internal uint Height;
        internal PixelFormat PixelFormat;
        internal PointL Position;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DesktopImageInfo { internal PointL PathSourceSize; internal RectL DesktopImageRegion; internal RectL DesktopImageClip; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RectL { internal int Left; internal int Top; internal int Right; internal int Bottom; }

    [StructLayout(LayoutKind.Explicit)]
    internal struct ModeUnion
    {
        [FieldOffset(0)] internal TargetMode TargetMode;
        [FieldOffset(0)] internal SourceMode SourceMode;
        [FieldOffset(0)] internal DesktopImageInfo DesktopImageInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ModeInfo
    {
        internal ModeInfoType InfoType;
        internal uint Id;
        internal Luid AdapterId;
        internal ModeUnion ModeInfoData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathSourceInfo { internal Luid AdapterId; internal uint Id; internal uint ModeInfoIdx; internal uint StatusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathTargetInfo
    {
        internal Luid AdapterId;
        internal uint Id;
        internal uint ModeInfoIdx;
        internal VideoOutputTechnology OutputTechnology;
        internal Rotation Rotation;
        internal Scaling Scaling;
        internal Rational RefreshRate;
        internal ScanLineOrdering ScanLineOrdering;
        [MarshalAs(UnmanagedType.Bool)] internal bool TargetAvailable;
        internal uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathInfo { internal PathSourceInfo SourceInfo; internal PathTargetInfo TargetInfo; internal uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DeviceInfoHeader { internal DeviceInfoType Type; internal uint Size; internal Luid AdapterId; internal uint Id; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct SourceDeviceName
    {
        internal DeviceInfoHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct TargetDeviceName
    {
        internal DeviceInfoHeader Header;
        internal uint Flags;
        internal VideoOutputTechnology OutputTechnology;
        internal ushort EdidManufactureId;
        internal ushort EdidProductCodeId;
        internal uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] internal string MonitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string MonitorDevicePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdvancedColorInfo
    {
        internal DeviceInfoHeader Header;
        internal uint Value;
        internal ColorEncoding ColorEncoding;
        internal uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdvancedColorInfo2
    {
        internal DeviceInfoHeader Header;
        internal uint Value;
        internal ColorEncoding ColorEncoding;
        internal uint BitsPerColorChannel;
        internal AdvancedColorMode ActiveColorMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SetAdvancedColorState { internal DeviceInfoHeader Header; internal uint EnableAdvancedColor; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SetHdrState { internal DeviceInfoHeader Header; internal uint EnableHdr; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct RtlOsVersionInfo
    {
        internal uint Size;
        internal uint Major;
        internal uint Minor;
        internal uint Build;
        internal uint PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string ServicePack;
    }

    [DllImport("user32.dll")]
    internal static extern int GetDisplayConfigBufferSizes(QueryDisplayConfigFlags flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    internal static extern int QueryDisplayConfig(QueryDisplayConfigFlags flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topologyId);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetDeviceInfo(ref SourceDeviceName request);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetDeviceInfo(ref TargetDeviceName request);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetDeviceInfo(ref AdvancedColorInfo request);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetDeviceInfo(ref AdvancedColorInfo2 request);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigSetDeviceInfo")]
    internal static extern int SetDeviceInfo(ref SetAdvancedColorState request);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigSetDeviceInfo")]
    internal static extern int SetDeviceInfo(ref SetHdrState request);

    [DllImport("user32.dll")]
    internal static extern int GetSystemMetrics(int index);

    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
    internal static extern int RtlGetVersion(ref RtlOsVersionInfo versionInfo);
}
