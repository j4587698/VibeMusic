using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed partial class NowPlayingViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCoverModeVisible))]
    [NotifyPropertyChangedFor(nameof(IsLyricsModeVisible))]
    private bool _isWideLayout;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCoverModeVisible))]
    [NotifyPropertyChangedFor(nameof(IsLyricsModeVisible))]
    private bool _isCompactLyricsVisible;

    [ObservableProperty]
    private bool _isTightLandscape;

    [ObservableProperty]
    private double _coverSize = 260;

    private double _lyricSeekPreviewTime = -1;

    [ObservableProperty]
    private bool _isLyricSeekPreviewVisible;

    [ObservableProperty]
    private string _lyricSeekPreviewTimeText = string.Empty;

    [ObservableProperty]
    private string _lyricSeekPreviewLineText = string.Empty;

    [ObservableProperty]
    private bool _isCommentsOpen;

    [ObservableProperty]
    private bool _isCommentsLoading;

    [ObservableProperty]
    private bool _isSendingComment;

    [ObservableProperty]
    private string _commentDraft = string.Empty;

    [ObservableProperty]
    private string _commentStatus = string.Empty;

    [ObservableProperty]
    private bool _canLoadMoreComments;

    [ObservableProperty]
    private double _commentsPanelWidth = 420;

    public ObservableCollection<KugouComment> Comments { get; } = new();
    public CommentThreadViewModel CommentThread { get; } = new();

    private int _commentsPage;
    private string _commentsSongKey = string.Empty;

    public PlayerService Player => PlayerService.Instance;

    public LyricsService Lyrics => LyricsService.Instance;

    public bool IsCoverModeVisible => IsWideLayout || !IsCompactLyricsVisible;

    public bool IsLyricsModeVisible => IsWideLayout || IsCompactLyricsVisible;

    [RelayCommand]
    private async Task ToggleCommentsAsync()
    {
        if (IsCommentsOpen)
        {
            IsCommentsOpen = false;
            return;
        }

        IsCommentsOpen = true;
        var currentSongKey = $"{Player.CurrentSong?.MixSongId}:{Player.CurrentSong?.Hash}";
        if (_commentsSongKey != currentSongKey) Comments.Clear();
        _commentsPage = 0;
        await LoadCommentsAsync(replace: true);
    }

    [RelayCommand]
    private async Task RefreshCommentsAsync()
    {
        if (IsCommentsLoading) return;
        _commentsPage = 0;
        await LoadCommentsAsync(replace: true);
    }

    private async Task LoadCommentsAsync(bool replace = false)
    {
        var song = Player.CurrentSong;
        if (song is null || song.MixSongId <= 0)
        {
            CommentStatus = "当前歌曲暂不支持加载评论";
            CanLoadMoreComments = false;
            return;
        }

        if (IsCommentsLoading) return;
        IsCommentsLoading = true;
        _commentsSongKey = $"{song.MixSongId}:{song.Hash}";
        var page = replace ? 1 : _commentsPage + 1;
        CommentStatus = "正在加载评论";
        try
        {
            var result = await MusicService.Client.GetMusicCommentsTypedAsync(song.MixSongId.ToString(), page, 30);
            MusicService.EnsureResponseSuccess(result.Raw, "获取歌曲评论失败");
            if (!ReferenceEquals(song, Player.CurrentSong) ||
                _commentsSongKey != $"{Player.CurrentSong?.MixSongId}:{Player.CurrentSong?.Hash}")
            {
                CommentStatus = "歌曲已切换，请重新加载评论";
                return;
            }

            if (replace) Comments.Clear();
            foreach (var comment in result.Items) Comments.Add(comment);
            _commentsPage = page;
            CanLoadMoreComments = Comments.Count < result.Total || result.Items.Count == 30;
            CommentStatus = Comments.Count == 0 ? "这首歌还没有评论" : $"共 {result.Total} 条评论";
        }
        catch (Exception ex)
        {
            CommentStatus = $"加载评论失败：{ex.Message}";
            CanLoadMoreComments = false;
        }
        finally
        {
            IsCommentsLoading = false;
        }
    }

    [RelayCommand]
    private async Task LoadMoreCommentsAsync()
    {
        if (!IsCommentsLoading && CanLoadMoreComments) await LoadCommentsAsync();
    }

    [RelayCommand]
    private async Task OpenCommentThreadAsync(KugouComment comment)
    {
        var song = Player.CurrentSong;
        if (comment is null || song is null || song.MixSongId <= 0) return;
        await CommentThread.ToggleAsync(
            comment,
            "song",
            song.MixSongId.ToString(),
            $"{song.Title} - {song.Artist}",
            song.MixSongId.ToString());
    }

    [RelayCommand]
    private async Task SendCommentAsync()
    {
        var content = CommentDraft.Trim();
        var song = Player.CurrentSong;
        if (content.Length == 0)
        {
            CommentStatus = "评论内容不能为空";
            return;
        }
        if (content.Length > 500)
        {
            CommentStatus = "评论不能超过 500 个字符";
            return;
        }
        if (song is null || song.MixSongId <= 0)
        {
            CommentStatus = "当前歌曲暂不支持评论";
            return;
        }
        if (!MusicService.IsLoggedIn)
        {
            CommentStatus = "请先登录酷狗账号，再发表评论";
            return;
        }
        if (IsCommentsLoading)
        {
            CommentStatus = "评论正在加载，请稍后再发送";
            return;
        }
        if (IsSendingComment) return;

        IsSendingComment = true;
        try
        {
            var response = await MusicService.Client.InvokeRouteAsync("/comment/music/send", new Dictionary<string, object?>
            {
                ["mixsongid"] = song.MixSongId.ToString(),
                ["hash"] = song.Hash,
                ["name"] = $"{song.Title} - {song.Artist}",
                ["content"] = content
            });
            MusicService.EnsureResponseSuccess(response, "发表评论失败");
            CommentDraft = string.Empty;
            CommentStatus = "评论已提交";
            _commentsPage = 0;
            await LoadCommentsAsync(replace: true);
        }
        catch (Exception ex)
        {
            CommentStatus = $"发表评论失败：{ex.Message}";
        }
        finally
        {
            IsSendingComment = false;
        }
    }

    [RelayCommand]
    private void Close()
    {
        ShellNavigationService.Instance.GoBack();
    }

    [RelayCommand]
    private void ToggleCompactLyrics()
    {
        if (!IsWideLayout)
        {
            IsCompactLyricsVisible = !IsCompactLyricsVisible;
        }
    }

    [RelayCommand]
    private void ToggleQueue()
    {
        ShellNavigationService.Instance.ToggleQueue();
    }

    [RelayCommand]
    private void TogglePlay()
    {
        Player.TogglePlayPause();
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync()
    {
        await Player.ToggleCurrentFavoriteAsync();
    }

    [RelayCommand]
    private async Task DownloadAsync()
    {
        await Player.DownloadAsync(null);
    }

    [RelayCommand]
    private void ToggleShuffle()
    {
        Player.ToggleShuffle();
    }

    [RelayCommand]
    private void CyclePlayMode()
    {
        Player.CyclePlayMode();
    }

    [RelayCommand]
    private void CycleRepeatMode()
    {
        Player.CyclePlayMode();
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        await Player.SkipNextAsync();
    }

    [RelayCommand]
    private async Task PreviousAsync()
    {
        await Player.SkipPreviousAsync();
    }

    [RelayCommand]
    private async Task PlayQueueSongAsync(KugouSong song)
    {
        await Player.PlayQueueSongAsync(song);
    }

    [RelayCommand]
    private async Task RemoveQueueSongAsync(KugouSong song)
    {
        await Player.RemoveFromQueueAsync(song);
    }

    [RelayCommand]
    private void ClearQueue()
    {
        Player.ClearQueue();
    }

    [RelayCommand]
    private void OpenLyrics()
    {
        if (IsWideLayout)
        {
            IsCompactLyricsVisible = true;
            return;
        }

        ShellNavigationService.Instance.OpenLyrics();
    }

    public void ShowLyricSeekPreview(LyricLine? line)
    {
        if (line is null || line.IsPlaceholder || line.StartTime < 0)
        {
            return;
        }

        _lyricSeekPreviewTime = line.StartTime;
        LyricSeekPreviewTimeText = string.IsNullOrWhiteSpace(line.TimeText) ? FormatTime(line.StartTime) : line.TimeText;
        LyricSeekPreviewLineText = line.Text;
        IsLyricSeekPreviewVisible = true;
    }

    public void HideLyricSeekPreview()
    {
        _lyricSeekPreviewTime = -1;
        LyricSeekPreviewTimeText = string.Empty;
        LyricSeekPreviewLineText = string.Empty;
        IsLyricSeekPreviewVisible = false;
    }

    [RelayCommand]
    private void ConfirmLyricSeekPreview()
    {
        if (_lyricSeekPreviewTime >= 0)
        {
            Player.Progress = _lyricSeekPreviewTime;
        }

        HideLyricSeekPreview();
    }

    [RelayCommand]
    private void CancelLyricSeekPreview()
    {
        HideLyricSeekPreview();
    }

    private static string FormatTime(double seconds)
    {
        var totalSeconds = (int)Math.Round(seconds);
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }
}
