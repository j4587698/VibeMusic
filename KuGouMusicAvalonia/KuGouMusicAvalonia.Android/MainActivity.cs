using Android.App;
using Android;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using Avalonia.Media;
using Android.Content;
using KuGouMusicAvalonia.Services;
using KuGouMusicAvalonia.Services.Update;
using LuminaUI.Video.Android;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: InternalsVisibleTo("KuGouMusicAvalonia.Android")]

namespace KuGouMusicAvalonia.Android;

[Activity(
    Label = "Vibe Music",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@mipmap/ic_launcher",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { "android.intent.category.LEANBACK_LAUNCHER" })]
public class MainActivity : AvaloniaMainActivity, IServiceConnection
{
    private const int NotificationPermissionRequestCode = 1001;
    private const int StoragePermissionRequestCode = 1002;
    private bool _isBound;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        MvVideoPlayerService.PlayerFactory = static () =>
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(24))
            {
                throw new PlatformNotSupportedException("LuminaUI 视频播放需要 Android 7.0 / API 24 或更高版本");
            }

            return new AndroidVideoPlayer();
        };

        var uiModeManager = GetSystemService(UiModeService) as UiModeManager;
        PlatformApplicationService.IsTelevision =
            uiModeManager?.CurrentModeType == UiMode.TypeTelevision
            || Intent?.HasCategory("android.intent.category.LEANBACK_LAUNCHER") == true;
        PlatformStoragePaths.ExternalDownloadsDirectory = "Music/VibeMusic";
        PlatformAudioStorage.Initialize(new AndroidMediaStoreAudioStorage(this));
        InitializeUpdateSupport();

        base.OnCreate(savedInstanceState);
        // TODO: Remove this workaround when https://github.com/AvaloniaUI/Avalonia/issues/21861 is fixed.
        foreach (var weight in new[] { FontWeight.Normal, FontWeight.Bold, FontWeight.Black })
        {
            if (!FontManager.Current.TryMatchCharacter('中', FontStyle.Normal, weight, FontStretch.Normal,
                    null, System.Globalization.CultureInfo.CurrentUICulture, out _))
            {
                global::Android.Util.Log.Warn("VibeMusic", $"Could not initialize the system CJK font fallback for {weight}.");
            }
        }
        PlatformApplicationService.ExitApplication = FinishAndRemoveTask;

        EnsureNotificationPermission();
        EnsureLegacyStoragePermission();
        AndroidMediaControlManager.Instance.Initialize(this);
        AndroidFloatingLyricsController.Instance.Initialize(this);
        FloatingLyricsService.Instance.RestorePersistedState();

        var intent = new Intent(this, typeof(PlaybackNotificationService));
        BindService(intent, this, Bind.AutoCreate);
    }

    protected override void OnResume()
    {
        base.OnResume();
        AndroidFloatingLyricsController.Instance.RefreshOverlayPermission();
        AndroidMediaControlManager.Instance.SyncNowPlayingNotification();
    }

    protected override void OnDestroy()
    {
        PlatformApplicationService.ExitApplication = null;
        if (_isBound)
        {
            UnbindService(this);
            _isBound = false;
        }
        AndroidFloatingLyricsController.Instance.Dispose();
        base.OnDestroy();
    }

    public void OnServiceConnected(ComponentName? name, IBinder? service)
    {
        _isBound = true;
    }

    public void OnServiceDisconnected(ComponentName? name)
    {
        _isBound = false;
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);

        if (requestCode == NotificationPermissionRequestCode
            && grantResults.Length > 0
            && grantResults[0] == Permission.Granted)
        {
            AndroidMediaControlManager.Instance.SyncNowPlayingNotification();
        }
    }

    private void EnsureNotificationPermission()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu)
        {
            return;
        }

        if (CheckSelfPermission(Manifest.Permission.PostNotifications) != Permission.Granted)
        {
            RequestPermissions(new[] { Manifest.Permission.PostNotifications }, NotificationPermissionRequestCode);
        }
    }

    private void EnsureLegacyStoragePermission()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            return;
        }

        if (CheckSelfPermission(Manifest.Permission.WriteExternalStorage) != Permission.Granted)
        {
            RequestPermissions(new[] { Manifest.Permission.WriteExternalStorage }, StoragePermissionRequestCode);
        }
    }

    /// <summary>
    /// 注入 ABI 与 versionCode 供更新清单匹配，并注册 Android 安装器。
    /// ABI 顺序决定了下载哪个变体：64 位设备优先 arm64-v8a，失败时回退 armeabi-v7a。
    /// </summary>
    private void InitializeUpdateSupport()
    {
        var abis = Build.SupportedAbis?.Where(abi => !string.IsNullOrWhiteSpace(abi)).ToArray();
        if (abis is not { Length: > 0 })
        {
            abis =
            [
                RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.Arm64 => "arm64-v8a",
                    Architecture.Arm => "armeabi-v7a",
                    Architecture.X64 => "x86_64",
                    Architecture.X86 => "x86",
                    var architecture => throw new PlatformNotSupportedException(
                        $"Unsupported Android process architecture '{architecture}'.")
                }
            ];
        }

        UpdatePlatform.Initialize(abis!, ResolveVersionCode());
        PlatformUpdateInstaller.Initialize(new AndroidUpdateInstaller(this));
    }

    private long ResolveVersionCode()
    {
        try
        {
            var info = PackageManager?.GetPackageInfo(PackageName!, PackageInfoFlags.MetaData);
            if (info is null)
            {
                return 0;
            }

#pragma warning disable CA1422 // VersionCode 在 API 28 以下是唯一可用的读取方式
            return OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
#pragma warning restore CA1422
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
