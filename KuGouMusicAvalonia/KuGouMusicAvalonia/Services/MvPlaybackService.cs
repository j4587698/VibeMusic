using CommunityToolkit.Mvvm.ComponentModel;
using KuGou.Lite;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.Services;

public sealed partial class MvPlaybackService : ObservableObject
{
    public static MvPlaybackService Instance { get; } = new();

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _artist = string.Empty;

    [ObservableProperty]
    private string _videoUrl = string.Empty;

    [ObservableProperty]
    private string _status = string.Empty;

    private long _playRequestId;

    private MvPlaybackService()
    {
    }

    public async Task PlayAsync(KugouVideo? video, string? artistFallback = null)
    {
        if (video is null || string.IsNullOrWhiteSpace(video.Hash))
        {
            ShellNavigationService.Instance.ShowToast("该 MV 缺少可用的视频标识");
            return;
        }

        var requestId = Interlocked.Increment(ref _playRequestId);
        Title = video.Title;
        Artist = video.ArtistName ?? artistFallback ?? string.Empty;
        VideoUrl = string.Empty;
        Status = "正在获取视频地址…";
        ShellNavigationService.Instance.OpenMvPlayer();

        try
        {
            var result = await MusicService.Client.GetVideoUrlTypedAsync(video.Hash);
            if (requestId != Volatile.Read(ref _playRequestId))
            {
                return;
            }

            if (MusicService.TryGetResponseError(result.Raw, out var errorMessage, out _, out _))
            {
                throw new InvalidOperationException(errorMessage);
            }

            if (!Uri.TryCreate(result.Data, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException("接口没有返回有效的 HTTP 视频地址");
            }

            Status = "正在连接视频…";
            VideoUrl = uri.AbsoluteUri;
        }
        catch (Exception ex)
        {
            if (requestId == Volatile.Read(ref _playRequestId))
            {
                Status = $"MV 播放失败：{ex.Message}";
            }
        }
    }

    public void Stop()
    {
        Interlocked.Increment(ref _playRequestId);
        VideoUrl = string.Empty;
        Status = string.Empty;
    }
}
