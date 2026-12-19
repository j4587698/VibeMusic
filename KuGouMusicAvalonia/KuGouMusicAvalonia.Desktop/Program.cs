using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using KuGouMusicAvalonia.Services;
using KuGouMusicAvalonia.Services.Update;
#if WINDOWS
using LuminaUI.Video.Windows;
#elif MACOS
using LuminaUI.Video.Apple;
#else
using LuminaUI.Video.Linux;
#endif
#if DEBUG
using LuminaUI.Diagnostics;
#endif

namespace KuGouMusicAvalonia.Desktop;

sealed class Program
{
    private const string SingleInstanceMutexName = "KuGouMusicAvalonia.VibeMusic.SingleInstance";

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            WriteCrashLog(e.ExceptionObject?.ToString() ?? "Unknown exception");
        };

        var isRestart = args.Contains("--restart", StringComparer.OrdinalIgnoreCase);

        using var singleInstanceMutex = new Mutex(false, SingleInstanceMutexName);
        var hasSingleInstance = false;

        if (isRestart)
        {
            for (var i = 0; i < 50; i++)
            {
                hasSingleInstance = TryAcquireSingleInstance(singleInstanceMutex);
                if (hasSingleInstance)
                {
                    break;
                }
                Thread.Sleep(100);
            }
        }
        else
        {
            hasSingleInstance = TryAcquireSingleInstance(singleInstanceMutex);
        }

        if (!hasSingleInstance)
        {
            return;
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex.ToString());
            throw;
        }
        finally
        {
            MacNowPlayingManager.DisposeCurrent();
            if (hasSingleInstance)
            {
                singleInstanceMutex.ReleaseMutex();
            }
        }
    }

    private static bool TryAcquireSingleInstance(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private static void WriteCrashLog(string content)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VibeMusic");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "crash.txt"), content);
        }
        catch
        {
            // Never let crash logging hide the original startup failure.
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        MvVideoPlayerService.PlayerFactory = static () =>
        {
#if WINDOWS
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                throw new PlatformNotSupportedException("LuminaUI 视频播放需要 Windows 10 19041 或更高版本");
            }

            return new WindowsVideoPlayer();
#elif MACOS
            if (!OperatingSystem.IsMacOSVersionAtLeast(11))
            {
                throw new PlatformNotSupportedException("LuminaUI 视频播放需要 macOS 11 或更高版本");
            }

            return new AppleVideoPlayer();
#else
            if (OperatingSystem.IsLinux())
            {
                return new LinuxVideoPlayer();
            }

            throw new PlatformNotSupportedException("当前桌面平台尚未配置 MV 视频播放器");
#endif
        };

        PlatformAudioStorage.Initialize(new FileSystemAudioStorage(() => MusicService.DownloadDirectory));
        PlatformUpdateInstaller.Initialize(new DesktopUpdateInstaller());
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .AfterSetup(_ =>
            {
                MacApplicationIcon.Initialize();
                MacNowPlayingManager.Initialize();
            })
#if DEBUG
            .UseLuminaUIDiagnostics()
#endif
            .WithInterFont()
            .LogToTrace();
    }

}
