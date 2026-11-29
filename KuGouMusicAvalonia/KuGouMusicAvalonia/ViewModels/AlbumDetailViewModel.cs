using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed class AlbumDetailHeaderSection
{
    public static AlbumDetailHeaderSection Instance { get; } = new();

    private AlbumDetailHeaderSection()
    {
    }
}

public sealed class AlbumDetailFooterSection
{
    public static AlbumDetailFooterSection Instance { get; } = new();

    private AlbumDetailFooterSection()
    {
    }
}

public partial class AlbumDetailViewModel : ViewModelBase
{
    private const int PageSize = 30;
    private int _currentPage;
    private int _totalSongs;
    private int _commentsPage;
    private long? _commentsAlbumId;

    public KugouAlbum Album { get; private set; }
    public ObservableCollection<KugouSong> Songs { get; } = new();
    public ObservableCollection<KugouComment> Comments { get; } = new();
    public ObservableCollection<object> PageItems { get; } = new();
    public CommentThreadViewModel CommentThread { get; } = new();

    [ObservableProperty]
    private bool _isCommentsOpen;

    [ObservableProperty]
    private bool _isLoadingComments;

    [ObservableProperty]
    private bool _isSendingComment;

    [ObservableProperty]
    private string _commentDraft = string.Empty;

    [ObservableProperty]
    private string _commentStatus = string.Empty;

    [ObservableProperty]
    private bool _canLoadMoreComments;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private bool _isLoadingMore;

    [ObservableProperty]
    private string _statusMessage = "正在加载专辑";

    public string Title => Album.Name;
    public string CoverUrl => Album.Pic;
    public string SingerName => Album.SingerName;
    public string Intro => Album.Intro;
    public bool HasIntro => !string.IsNullOrWhiteSpace(Album.Intro);
    public string MetaText
    {
        get
        {
            var parts = new[]
            {
                Album.PublishTime,
                Album.Language,
                Album.SongCount > 0 ? $"{Album.SongCount} 首歌曲" : string.Empty
            }.Where(part => !string.IsNullOrWhiteSpace(part));
            return string.Join(" · ", parts);
        }
    }

    public bool CanLoadMore => !IsLoading && !IsLoadingMore && _totalSongs > Songs.Count;

    public AlbumDetailViewModel(KugouAlbum album)
    {
        Album = album;
        RebuildPageItems();
        _ = LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsLoading || Album.Id <= 0) return;
        IsLoading = true;
        _currentPage = 0;
        _totalSongs = 0;
        Songs.Clear();
        RebuildPageItems();
        StatusMessage = "正在加载专辑信息和歌曲";

        string? detailWarning = null;
        try
        {
            var detail = await MusicService.Client.GetAlbumDetailTypedAsync(Album.Id);
            MusicService.EnsureResponseSuccess(detail.Raw, "获取专辑信息失败");
            if (detail.Data is { Id: > 0 } updatedAlbum)
            {
                Album = updatedAlbum;
                OnPropertyChanged(nameof(Album));
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(CoverUrl));
                OnPropertyChanged(nameof(SingerName));
                OnPropertyChanged(nameof(Intro));
                OnPropertyChanged(nameof(HasIntro));
                OnPropertyChanged(nameof(MetaText));
            }
        }
        catch (System.Exception ex)
        {
            detailWarning = $"专辑信息加载失败：{ex.Message}";
        }

        await LoadSongPageAsync(1, detailWarning);
        IsLoading = false;
        OnPropertyChanged(nameof(CanLoadMore));
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (!CanLoadMore) return;
        await LoadSongPageAsync(_currentPage + 1);
    }

    [RelayCommand]
    private void Back()
    {
        ShellNavigationService.Instance.GoBack();
    }

    [RelayCommand]
    private async Task ToggleCommentsAsync()
    {
        if (IsCommentsOpen)
        {
            IsCommentsOpen = false;
            return;
        }

        if (Album.Id <= 0)
        {
            CommentStatus = "专辑缺少评论所需的 ID";
            IsCommentsOpen = true;
            return;
        }

        IsCommentsOpen = true;
        if (_commentsAlbumId != Album.Id)
            Comments.Clear();
        _commentsPage = 0;
        await LoadCommentsAsync(replace: true);
    }

    [RelayCommand]
    private async Task RefreshCommentsAsync()
    {
        if (IsLoadingComments) return;
        _commentsPage = 0;
        await LoadCommentsAsync(replace: true);
    }

    private async Task LoadCommentsAsync(bool replace = false)
    {
        var albumId = Album.Id;
        if (albumId <= 0)
        {
            CommentStatus = "专辑缺少评论所需的 ID";
            CanLoadMoreComments = false;
            return;
        }
        if (IsLoadingComments) return;

        IsLoadingComments = true;
        var page = replace ? 1 : _commentsPage + 1;
        CommentStatus = "正在加载专辑评论";
        try
        {
            var result = await MusicService.Client.GetAlbumCommentsTypedAsync(albumId.ToString(), page, PageSize);
            MusicService.EnsureResponseSuccess(result.Raw, "获取专辑评论失败");
            if (albumId != Album.Id)
            {
                CommentStatus = "专辑已变化，请重新加载评论";
                return;
            }

            if (replace) Comments.Clear();
            foreach (var comment in result.Items) Comments.Add(comment);
            _commentsPage = page;
            _commentsAlbumId = albumId;
            CanLoadMoreComments = Comments.Count < result.Total || result.Items.Count == PageSize;
            CommentStatus = Comments.Count == 0 ? "这张专辑还没有评论" : $"共 {result.Total} 条评论";
        }
        catch (System.Exception ex)
        {
            CommentStatus = $"加载评论失败：{ex.Message}";
            CanLoadMoreComments = false;
        }
        finally
        {
            IsLoadingComments = false;
        }
    }

    [RelayCommand]
    private async Task LoadMoreCommentsAsync()
    {
        if (!IsLoadingComments && CanLoadMoreComments)
            await LoadCommentsAsync();
    }

    [RelayCommand]
    private async Task OpenCommentThreadAsync(KugouComment comment)
    {
        if (comment is null || Album.Id <= 0) return;
        await CommentThread.ToggleAsync(comment, "album", Album.Id.ToString(), Title);
    }

    [RelayCommand]
    private async Task SendCommentAsync()
    {
        var content = CommentDraft.Trim();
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
        if (Album.Id <= 0)
        {
            CommentStatus = "专辑缺少评论所需的 ID";
            return;
        }
        if (!MusicService.IsLoggedIn)
        {
            CommentStatus = "请先登录酷狗账号，再发表评论";
            return;
        }
        if (IsLoadingComments || IsSendingComment) return;

        IsSendingComment = true;
        try
        {
            var response = await MusicService.Client.InvokeRouteAsync("/comment/album/send", new System.Collections.Generic.Dictionary<string, object?>
            {
                ["album_id"] = Album.Id.ToString(),
                ["name"] = Title,
                ["content"] = content
            });
            MusicService.EnsureResponseSuccess(response, "发表评论失败");
            CommentDraft = string.Empty;
            CommentStatus = "评论已提交";
            _commentsPage = 0;
            await LoadCommentsAsync(replace: true);
        }
        catch (System.Exception ex)
        {
            CommentStatus = $"发表评论失败：{ex.Message}";
        }
        finally
        {
            IsSendingComment = false;
        }
    }

    [RelayCommand]
    private async Task PlayAllAsync()
    {
        if (Songs.Count == 0) return;
        await PlayerService.Instance.PlayQueueAsync(Songs.ToList(), 0, Title, replaceQueue: true);
    }

    [RelayCommand]
    private void QueueAll()
    {
        if (Songs.Count == 0) return;
        var added = PlayerService.Instance.AppendToQueue(Songs.ToList(), Title);
        StatusMessage = added > 0 ? $"已加入 {added} 首到播放队列" : "这些歌曲已在播放队列中";
    }

    [RelayCommand]
    private async Task PlaySongAsync(KugouSong song)
    {
        if (song is null) return;
        if (PlayerService.IsSameSong(song, PlayerService.Instance.CurrentSong))
        {
            PlayerService.Instance.TogglePlayPause();
            return;
        }
        PlayerService.Instance.AppendToQueue(new[] { song }, Title);
        await PlayerService.Instance.PlayQueueSongAsync(song);
    }

    [RelayCommand]
    private void AddSongToQueue(KugouSong song)
    {
        if (song is null) return;
        PlayerService.Instance.AppendToQueue(new[] { song }, Title);
    }

    [RelayCommand]
    private async Task DownloadSongAsync(KugouSong song)
    {
        await PlayerService.Instance.DownloadAsync(song);
    }

    private async Task LoadSongPageAsync(int page, string? detailWarning = null)
    {
        IsLoadingMore = page > 1;
        StatusMessage = page > 1 ? "正在加载更多歌曲" : "正在加载专辑歌曲";
        try
        {
            var result = await MusicService.Client.GetAlbumSongsTypedAsync(Album.Id, page, PageSize);
            MusicService.EnsureResponseSuccess(result.Raw, "获取专辑歌曲失败");
            _currentPage = page;
            foreach (var song in result.Items)
            {
                Songs.Add(song);
            }

            _totalSongs = result.Total > 0 ? result.Total : Songs.Count;
            StatusMessage = Songs.Count > 0
                ? $"已加载 {Songs.Count}/{_totalSongs} 首歌曲"
                : "该专辑暂时没有歌曲";
            if (!string.IsNullOrWhiteSpace(detailWarning))
            {
                StatusMessage = $"{StatusMessage} · {detailWarning}";
            }
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"专辑歌曲加载失败：{ex.Message}";
            if (!string.IsNullOrWhiteSpace(detailWarning))
            {
                StatusMessage = $"{StatusMessage} · {detailWarning}";
            }
        }
        finally
        {
            IsLoadingMore = false;
            RebuildPageItems();
            OnPropertyChanged(nameof(CanLoadMore));
        }
    }

    private void RebuildPageItems()
    {
        PageItems.Clear();
        PageItems.Add(AlbumDetailHeaderSection.Instance);
        foreach (var song in Songs)
        {
            PageItems.Add(song);
        }
        PageItems.Add(AlbumDetailFooterSection.Instance);
    }
}
