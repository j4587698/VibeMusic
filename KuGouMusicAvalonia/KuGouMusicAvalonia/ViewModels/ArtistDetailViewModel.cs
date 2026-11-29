using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed class ArtistDetailHeaderSection
{
    public static ArtistDetailHeaderSection Instance { get; } = new();

    private ArtistDetailHeaderSection()
    {
    }
}

public sealed class ArtistDetailFooterSection
{
    public static ArtistDetailFooterSection Instance { get; } = new();

    private ArtistDetailFooterSection()
    {
    }
}

public partial class ArtistDetailViewModel : ViewModelBase
{
    private const int SongPageSize = 80;
    private int _currentPage;
    private int _totalSongs;

    public KugouArtist Artist { get; }

    [ObservableProperty]
    private ObservableCollection<KugouSong> _songs = new();

    public ObservableCollection<KugouAlbum> Albums { get; } = new();

    public ObservableCollection<object> PageItems { get; } = new();

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isLoadingMore;

    [ObservableProperty]
    private bool _isLoadingAlbums;

    [ObservableProperty]
    private string _albumStatusMessage = "正在加载专辑";

    [ObservableProperty]
    private string _statusMessage = "正在加载歌手歌曲";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArtistFollowed))]
    [NotifyPropertyChangedFor(nameof(IsArtistNotFollowed))]
    [NotifyPropertyChangedFor(nameof(FollowTooltip))]
    private bool? _isFollowed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanToggleFollow))]
    private bool _isUpdatingFollow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFollowStatusMessage))]
    private string _followStatusMessage = string.Empty;

    public string Title => Artist.Name;
    public string CoverUrl => Artist.Pic;
    public string Intro => Artist.Intro;
    public bool HasIntro => !string.IsNullOrWhiteSpace(Artist.Intro);
    public bool IsArtistFollowed => IsFollowed == true;
    public bool IsArtistNotFollowed => IsFollowed != true;
    public bool CanToggleFollow => !IsUpdatingFollow && Artist.Id > 0 && MusicService.IsLoggedIn;
    public bool HasFollowStatusMessage => !string.IsNullOrWhiteSpace(FollowStatusMessage);
    public string FollowTooltip => !MusicService.IsLoggedIn
        ? "登录后可关注歌手"
        : IsFollowed == true ? "取消关注歌手" : "关注歌手";
    public string MetaText => Songs.Count > 0
        ? $"已加载 {Songs.Count}/{(_totalSongs > 0 ? _totalSongs : Songs.Count)} 首可播放歌曲 · 热度 {Artist.Heat} · {Artist.FansCount} 粉丝"
        : $"热度 {Artist.Heat} · {Artist.FansCount} 粉丝";

    public bool CanLoadMore => !IsLoading && !IsLoadingMore && _totalSongs > Songs.Count;

    public ArtistDetailViewModel(KugouArtist artist)
    {
        Artist = artist;
        IsFollowed = artist.IsFollowed;
        RebuildPageItems();
        _ = LoadSongsAsync();
        _ = LoadAlbumsAsync();
    }

    [RelayCommand]
    private async Task LoadAlbumsAsync()
    {
        if (IsLoadingAlbums || Artist.Id <= 0) return;
        IsLoadingAlbums = true;
        AlbumStatusMessage = "正在加载专辑";
        try
        {
            var result = await MusicService.Client.GetArtistAlbumsTypedAsync(Artist.Id, page: 1, pageSize: 30);
            MusicService.EnsureResponseSuccess(result.Raw, "获取歌手专辑失败");
            Albums.Clear();
            foreach (var album in result.Items.Where(album => album.Id > 0))
            {
                Albums.Add(album);
            }

            AlbumStatusMessage = Albums.Count > 0
                ? $"共 {(result.Total > 0 ? result.Total : Albums.Count)} 张专辑"
                : "暂无专辑";
        }
        catch (System.Exception ex)
        {
            AlbumStatusMessage = $"专辑加载失败：{ex.Message}";
        }
        finally
        {
            IsLoadingAlbums = false;
        }
    }

    [RelayCommand]
    private void OpenAlbum(KugouAlbum album)
    {
        if (album is { Id: > 0 })
        {
            ShellNavigationService.Instance.OpenAlbumDetail(album);
        }
    }

    [RelayCommand]
    private async Task ToggleFollowAsync()
    {
        if (!CanToggleFollow) return;
        var shouldFollow = IsFollowed != true;
        IsUpdatingFollow = true;
        FollowStatusMessage = shouldFollow ? "正在关注歌手…" : "正在取消关注…";

        try
        {
            var response = await MusicService.Client.InvokeRouteAsync(
                shouldFollow ? "/artist/follow" : "/artist/unfollow",
                new System.Collections.Generic.Dictionary<string, object?> { ["id"] = Artist.Id });
            MusicService.EnsureResponseSuccess(response, shouldFollow ? "关注歌手失败" : "取消关注失败");
            IsFollowed = shouldFollow;
            FollowStatusMessage = shouldFollow ? "已关注歌手" : "已取消关注";
        }
        catch (System.Exception ex)
        {
            FollowStatusMessage = ex.Message;
        }
        finally
        {
            IsUpdatingFollow = false;
        }
    }

    [RelayCommand]
    private async Task LoadSongsAsync()
    {
        if (IsLoading) return;
        _currentPage = 0;
        _totalSongs = 0;
        Songs.Clear();
        RebuildPageItems();
        OnSongsChanged();
        await LoadSongPageAsync(reset: true);
    }

    [RelayCommand]
    private async Task LoadMoreSongsAsync()
    {
        if (!CanLoadMore) return;
        await LoadSongPageAsync(reset: false);
    }

    private async Task LoadSongPageAsync(bool reset)
    {
        if (reset && IsLoading || !reset && IsLoadingMore) return;
        IsLoading = true;
        if (!reset)
        {
            IsLoading = false;
            IsLoadingMore = true;
        }

        StatusMessage = reset ? "正在加载歌手歌曲" : "正在加载更多歌曲";

        try
        {
            var nextPage = reset ? 1 : _currentPage + 1;
            var result = await MusicService.Client.GetArtistSongsTypedAsync(Artist.Id, page: nextPage, pageSize: SongPageSize);
            _currentPage = nextPage;
            _totalSongs = result.Total > 0 ? result.Total : Songs.Count + result.Items.Count;

            foreach (var song in result.Items.Where(song => !Songs.Any(existing => IsSameSong(existing, song))))
            {
                Songs.Add(song);
            }

            StatusMessage = Songs.Count > 0
                ? $"已加载 {Songs.Count}/{_totalSongs} 首歌曲"
                : "该歌手暂时没有可播放歌曲";
            RebuildPageItems();
            OnSongsChanged();
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"歌手歌曲加载失败：{ex.Message}";
        }
        finally
        {
            if (reset)
            {
                IsLoading = false;
            }
            else
            {
                IsLoadingMore = false;
            }

            OnSongsChanged();
        }
    }

    [RelayCommand]
    private void Back()
    {
        ShellNavigationService.Instance.GoBack();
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
        PlayerService.Instance.AppendToQueue(new[] { song });
        await PlayerService.Instance.PlayQueueSongAsync(song);
    }

    [RelayCommand]
    private void AddSongToQueue(KugouSong song)
    {
        if (song is null) return;
        PlayerService.Instance.AppendToQueue(new[] { song });
    }

    [RelayCommand]
    private async Task DownloadSongAsync(KugouSong song)
    {
        await PlayerService.Instance.DownloadAsync(song);
    }

    private void OnSongsChanged()
    {
        OnPropertyChanged(nameof(MetaText));
        OnPropertyChanged(nameof(CanLoadMore));
    }

    private void RebuildPageItems()
    {
        PageItems.Clear();
        PageItems.Add(ArtistDetailHeaderSection.Instance);
        foreach (var song in Songs)
        {
            PageItems.Add(song);
        }

        PageItems.Add(ArtistDetailFooterSection.Instance);
    }

    private static bool IsSameSong(KugouSong left, KugouSong right)
    {
        if (left.MixSongId > 0 && right.MixSongId > 0)
        {
            return left.MixSongId == right.MixSongId;
        }

        return !string.IsNullOrWhiteSpace(left.Hash) && string.Equals(left.Hash, right.Hash, System.StringComparison.OrdinalIgnoreCase);
    }
}
