using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Platform;

namespace KuGouMusicAvalonia.Desktop;

internal static class MacApplicationIcon
{
    [DllImport("libVibeMusicMac.dylib", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool VibeSetApplicationIcon(byte[] bytes, int length);

    public static void Initialize()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        using var asset = AssetLoader.Open(new Uri("avares://KuGouMusicAvalonia/Assets/vibe-logo.png"));
        using var buffer = new MemoryStream();
        asset.CopyTo(buffer);
        var bytes = buffer.ToArray();
        if (!VibeSetApplicationIcon(bytes, bytes.Length))
        {
            Trace.TraceWarning("Failed to load the macOS application icon.");
        }
    }
}
