using System.Buffers;
using System.Runtime.InteropServices;

namespace NightBloom.Interop;

internal static class ProcessNative
{
    private const uint QueryLimitedInformation = 0x1000;
    private const int ErrorInsufficientBuffer = 122;

    /// <summary>Résout le chemin de l'image sans énumérer les modules, contrairement à Process.MainModule.</summary>
    internal static bool TryGetImagePath(int processId, out string? path)
    {
        path = null;
        var handle = OpenProcess(QueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero) return false;
        try
        {
            var capacity = 260;
            while (true)
            {
                var buffer = ArrayPool<char>.Shared.Rent(capacity);
                try
                {
                    var size = capacity;
                    if (QueryFullProcessImageName(handle, 0, buffer, ref size))
                    {
                        path = new string(buffer, 0, size);
                        return true;
                    }
                    if (Marshal.GetLastWin32Error() != ErrorInsufficientBuffer || capacity >= 32768) return false;
                }
                finally { ArrayPool<char>.Shared.Return(buffer); }
                capacity *= 2;
            }
        }
        finally { CloseHandle(handle); }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, [Out] char[] exeName, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
