using System;
using LuminaUI.Video;

namespace KuGouMusicAvalonia.Services;

public static class MvVideoPlayerService
{
    public static Func<IVideoPlayer>? PlayerFactory { get; set; }

    public static IVideoPlayer CreatePlayer()
    {
        return PlayerFactory?.Invoke()
            ?? throw new PlatformNotSupportedException("当前平台没有配置 MV 视频播放器");
    }
}
