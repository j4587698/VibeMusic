using Foundation;
using UIKit;
using Avalonia;
using Avalonia.Controls;
using Avalonia.iOS;
using Avalonia.Media;
using KuGouMusicAvalonia.Services;
using LuminaUI.Video.Apple;
using System;
using System.IO;

namespace KuGouMusicAvalonia.iOS;

// The UIApplicationDelegate for the application. This class is responsible for launching the 
// User Interface of the application, as well as listening (and optionally responding) to 
// application events from iOS.
[Register("AppDelegate")]
#pragma warning disable CA1711 // Identifiers should not have incorrect suffix
public partial class AppDelegate : AvaloniaAppDelegate<App>
#pragma warning restore CA1711 // Identifiers should not have incorrect suffix
{
    [Export("application:didFinishLaunchingWithOptions:")]
    public new bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        MvVideoPlayerService.PlayerFactory = static () =>
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(15))
            {
                throw new PlatformNotSupportedException("LuminaUI 视频播放需要 iOS 15 或更高版本");
            }

            return new AppleVideoPlayer();
        };

        var docPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        PlatformStoragePaths.ExternalDownloadsDirectory = Path.Combine(docPath, "VibeMusic");
        Directory.CreateDirectory(PlatformStoragePaths.ExternalDownloadsDirectory);
        PlatformAudioStorage.Initialize(new FileSystemAudioStorage(() => MusicService.DownloadDirectory));
        var result = base.FinishedLaunching(application, launchOptions);
        PlatformApplicationService.ExitApplication = () => Environment.Exit(0);
        IosMediaControlManager.Instance.Initialize();
        return result;
    }

    [Export("applicationWillTerminate:")]
    public void WillTerminate(UIApplication application)
    {
        PlatformApplicationService.ExitApplication = null;
        IosMediaControlManager.Instance.Dispose();
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        return base.CustomizeAppBuilder(builder)
            .WithInterFont();
    }
}
