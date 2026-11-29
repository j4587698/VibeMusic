using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed class PlaylistDetailHeaderSection
{
    public static PlaylistDetailHeaderSection Instance { get; } = new();

    private PlaylistDetailHeaderSection()
    {
    }
}

public sealed class PlaylistLoadMoreSentinel
{
    public static PlaylistLoadMoreSentinel Instance { get; } = new();

    private PlaylistLoadMoreSentinel()
    {
    }
}

public partial class PlaylistDetailViewModel : ViewModelBase
{
    private IStorageProvider? _storageProvider;

    public KugouPlaylist Playlist { get; }

    [ObservableProperty]
    private ObservableCollection<KugouSong> _songs = new();

    public ObservableCollection<object> PageItems { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManage))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManage))]
    private bool _isLoadingMore;

    [ObservableProperty]
    private bool _canLoadMore = true;

    [ObservableProperty]
    private string _statusMessage = "正在加载歌单歌曲";

    private int _currentPage = 1;
    private const int PageSize = 100;
    private EditablePlaylist? _editablePlaylist;
    private long _listVersion;
    private bool _lastLoadSucceeded;
    private int _songCount;
    private string? _updatedTitle;
    private string? _updatedIntro;
    private string? _updatedCover;
    private byte[]? _pendingCoverBytes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirmCover))]
    [NotifyPropertyChangedFor(nameof(HasPendingCoverPreview))]
    private Bitmap? _pendingCoverPreview;

    [ObservableProperty]
    private bool _isCoverPreviewOpen;

    [ObservableProperty]
    private double _cropZoom = 1;

    [ObservableProperty]
    private double _cropOffsetX = 0.5;

    [ObservableProperty]
    private double _cropOffsetY = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCoverStatusMessage))]
    private string _coverStatusMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManage))]
    [NotifyPropertyChangedFor(nameof(CanConfirmCover))]
    private bool _isManaging;

    [ObservableProperty]
    private bool _isEditorOpen;

    [ObservableProperty]
    private bool _isPlaylistActionsMenuOpen;

    [ObservableProperty]
    private bool _isDeletePlaylistConfirmationOpen;

    [ObservableProperty]
    private string _editName = string.Empty;

    [ObservableProperty]
    private string _editIntro = string.Empty;

    [ObservableProperty]
    private bool _isPlaylistCommentsOpen;

    [ObservableProperty]
    private bool _isLoadingPlaylistComments;

    [ObservableProperty]
    private bool _isSendingPlaylistComment;

    [ObservableProperty]
    private string _playlistCommentDraft = string.Empty;

    [ObservableProperty]
    private string _playlistCommentStatus = string.Empty;

    [ObservableProperty]
    private bool _canLoadMorePlaylistComments;

    public ObservableCollection<KugouComment> PlaylistComments { get; } = new();
    public CommentThreadViewModel CommentThread { get; } = new();

    private int _playlistCommentsPage;
    private string? _playlistCommentResourceId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShareUrl))]
    private string _shareUrl = string.Empty;

    public bool HasShareUrl => !string.IsNullOrWhiteSpace(ShareUrl);
    public bool HasCoverStatusMessage => !string.IsNullOrWhiteSpace(CoverStatusMessage);
    public bool HasPendingCoverPreview => PendingCoverPreview is not null;
    public bool CanConfirmCover => HasPendingCoverPreview && !IsManaging;
    public bool CanManage => _editablePlaylist is not null && !IsManaging && !IsLoading && !IsLoadingMore;
    public string Title => _updatedTitle ?? Playlist.Name;
    public string Subtitle => string.IsNullOrWhiteSpace(Playlist.Nickname) ? "歌单" : Playlist.Nickname;
    public string CoverUrl => _updatedCover ?? Playlist.Pic;
    public string Intro => string.IsNullOrWhiteSpace(_updatedIntro ?? Playlist.Intro) ? "这个歌单还没有简介" : _updatedIntro ?? Playlist.Intro;
    public string MetaText => $"{_songCount} 首 · 播放 {Playlist.PlayCount}";

    private string? PlaylistCommentResourceId =>
        !string.IsNullOrWhiteSpace(Playlist.GlobalCollectionId) ? Playlist.GlobalCollectionId :
        !string.IsNullOrWhiteSpace(Playlist.ListCreateGid) ? Playlist.ListCreateGid :
        null;

    public void SetStorageProvider(IStorageProvider? storageProvider)
    {
        _storageProvider = storageProvider;
    }

    public PlaylistDetailViewModel(KugouPlaylist playlist)
    {
        Playlist = playlist;
        _songCount = playlist.Count;
        RebuildPageItems();
        _ = LoadSongsAsync();
    }

    [RelayCommand]
    private async Task LoadSongsAsync()
    {
        if (IsLoading || IsLoadingMore) return;
        _lastLoadSucceeded = false;
        IsLoading = true;
        _currentPage = 1;
        CanLoadMore = true;
        Songs.Clear();
        RebuildPageItems();
        StatusMessage = "正在加载歌单歌曲";

        try
        {
            _editablePlaylist = null;
            string? managementError = null;
            try
            {
                _editablePlaylist = await PlaylistManagementService.FindEditableAsync(Playlist);
                if (_editablePlaylist is not null) ApplyMetadata(_editablePlaylist.Playlist);
            }
            catch (Exception ex)
            {
                managementError = $"；编辑已禁用：{ex.Message}";
            }
            await FetchPageAsync();
            _lastLoadSucceeded = true;
            if (managementError is not null) StatusMessage += managementError;
        }
        catch (Exception ex)
        {
            StatusMessage = $"加载歌单失败：{ex.Message}";
            CanLoadMore = false;
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(CanManage));
            RebuildPageItems();
        }
    }

    [RelayCommand]
    private async Task LoadNextPageAsync()
    {
        if (IsLoading || IsLoadingMore || !CanLoadMore) return;
        IsLoadingMore = true;

        try
        {
            _currentPage++;
            await FetchPageAsync();
        }
        catch (Exception ex)
        {
            _currentPage--;
            CanLoadMore = false;
            StatusMessage = $"加载更多失败：{ex.Message}";
            RebuildPageItems();
        }
        finally
        {
            IsLoadingMore = false;
            OnPropertyChanged(nameof(CanManage));
        }
    }

    private async Task FetchPageAsync()
    {
        var listId = _editablePlaylist?.Playlist.Listid ?? (Playlist.Listid is > 0 ? Playlist.Listid :
                     Playlist.OriginalId is > 0 ? Playlist.OriginalId :
                     Playlist.Id > 0 ? (int?)Playlist.Id : null);
        var listIdStr = listId?.ToString();
        var globalId = !string.IsNullOrWhiteSpace(Playlist.GlobalCollectionId) ? Playlist.GlobalCollectionId! : Playlist.Id.ToString();
        
        KugouListResult<KugouSong>? result = null;
        if (!string.IsNullOrWhiteSpace(listIdStr) && listIdStr != "0")
        {
            result = await MusicService.Client.GetPlaylistTracksNewTypedAsync(listIdStr, page: _currentPage, pageSize: PageSize);
            if (_editablePlaylist is not null)
            {
                MusicService.EnsureResponseSuccess(result.Raw, "获取自己的歌单歌曲失败");
                using var json = result.Raw.TryParseJson();
                _listVersion = PlaylistManagementService.ReadVersion(json?.RootElement, "list_ver");
            }
        }
        
        if (result is null || result.Items.Count == 0 && _editablePlaylist is null)
        {
            result = await MusicService.Client.GetPlaylistTracksTypedAsync(globalId, page: _currentPage, pageSize: PageSize);
        }
        if (result is not null) MusicService.EnsureResponseSuccess(result.Raw, "获取歌单歌曲失败");
        
        var newSongs = new List<KugouSong>();
        if (result?.Items != null && result.Items.Count > 0)
        {
            newSongs.AddRange(result.Items);
            if (result.Items.Count < PageSize)
            {
                CanLoadMore = false;
            }
        }
        else
        {
            CanLoadMore = false;
        }

        if (_editablePlaylist is null && _currentPage == 1 && newSongs.Count == 0 && Playlist.Songs is { Count: > 0 })
        {
            newSongs.AddRange(Playlist.Songs);
            CanLoadMore = false;
        }
        if (_editablePlaylist is not null && _currentPage == 1 && newSongs.Count == 0)
        {
            _songCount = 0;
            OnPropertyChanged(nameof(MetaText));
        }
        
        foreach (var song in newSongs)
        {
            Songs.Add(song);
        }

        AppendToPageItems(newSongs);
        StatusMessage = Songs.Count > 0 ? $"已加载 {Songs.Count} 首歌曲" : "该歌单暂时没有歌曲";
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

    [RelayCommand]
    private void OpenEditor()
    {
        if (!CanManage) return;
        EditName = Title;
        EditIntro = _updatedIntro ?? Playlist.Intro;
        IsEditorOpen = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        if (!IsManaging) IsEditorOpen = false;
    }

    [RelayCommand]
    private async Task TogglePlaylistCommentsAsync()
    {
        if (IsPlaylistCommentsOpen)
        {
            IsPlaylistCommentsOpen = false;
            return;
        }

        if (string.IsNullOrWhiteSpace(PlaylistCommentResourceId))
        {
            PlaylistCommentStatus = "歌单缺少评论所需的全局 ID";
            IsPlaylistCommentsOpen = true;
            return;
        }

        IsPlaylistCommentsOpen = true;
        if (_playlistCommentResourceId != PlaylistCommentResourceId)
            PlaylistComments.Clear();
        _playlistCommentsPage = 0;
        await LoadPlaylistCommentsAsync(replace: true);
    }

    [RelayCommand]
    private async Task RefreshPlaylistCommentsAsync()
    {
        if (IsLoadingPlaylistComments) return;
        _playlistCommentsPage = 0;
        await LoadPlaylistCommentsAsync(replace: true);
    }

    private async Task LoadPlaylistCommentsAsync(bool replace = false)
    {
        var resourceId = PlaylistCommentResourceId;
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            PlaylistCommentStatus = "歌单缺少评论所需的全局 ID";
            CanLoadMorePlaylistComments = false;
            return;
        }
        if (IsLoadingPlaylistComments) return;

        IsLoadingPlaylistComments = true;
        var page = replace ? 1 : _playlistCommentsPage + 1;
        PlaylistCommentStatus = "正在加载歌单评论";
        try
        {
            var result = await MusicService.Client.GetPlaylistCommentsTypedAsync(resourceId, page, 30);
            MusicService.EnsureResponseSuccess(result.Raw, "获取歌单评论失败");
            if (resourceId != PlaylistCommentResourceId)
            {
                PlaylistCommentStatus = "歌单已变化，请重新加载评论";
                return;
            }

            if (replace) PlaylistComments.Clear();
            foreach (var comment in result.Items) PlaylistComments.Add(comment);
            _playlistCommentsPage = page;
            _playlistCommentResourceId = resourceId;
            CanLoadMorePlaylistComments = PlaylistComments.Count < result.Total || result.Items.Count == 30;
            PlaylistCommentStatus = PlaylistComments.Count == 0 ? "这个歌单还没有评论" : $"共 {result.Total} 条评论";
        }
        catch (Exception ex)
        {
            PlaylistCommentStatus = $"加载评论失败：{ex.Message}";
            CanLoadMorePlaylistComments = false;
        }
        finally
        {
            IsLoadingPlaylistComments = false;
        }
    }

    [RelayCommand]
    private async Task LoadMorePlaylistCommentsAsync()
    {
        if (!IsLoadingPlaylistComments && CanLoadMorePlaylistComments)
            await LoadPlaylistCommentsAsync();
    }

    [RelayCommand]
    private async Task OpenPlaylistCommentThreadAsync(KugouComment comment)
    {
        var resourceId = PlaylistCommentResourceId;
        if (comment is null || string.IsNullOrWhiteSpace(resourceId)) return;
        await CommentThread.ToggleAsync(comment, "playlist", resourceId, Title);
    }

    [RelayCommand]
    private async Task SendPlaylistCommentAsync()
    {
        var content = PlaylistCommentDraft.Trim();
        var resourceId = PlaylistCommentResourceId;
        if (content.Length == 0)
        {
            PlaylistCommentStatus = "评论内容不能为空";
            return;
        }
        if (content.Length > 500)
        {
            PlaylistCommentStatus = "评论不能超过 500 个字符";
            return;
        }
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            PlaylistCommentStatus = "歌单缺少评论所需的全局 ID";
            return;
        }
        if (!MusicService.IsLoggedIn)
        {
            PlaylistCommentStatus = "请先登录酷狗账号，再发表评论";
            return;
        }
        if (IsLoadingPlaylistComments || IsSendingPlaylistComment) return;

        IsSendingPlaylistComment = true;
        try
        {
            var response = await MusicService.Client.InvokeRouteAsync("/comment/playlist/send", new Dictionary<string, object?>
            {
                ["playlist_id"] = resourceId,
                ["name"] = Title,
                ["content"] = content
            });
            MusicService.EnsureResponseSuccess(response, "发表评论失败");
            PlaylistCommentDraft = string.Empty;
            PlaylistCommentStatus = "评论已提交";
            _playlistCommentsPage = 0;
            await LoadPlaylistCommentsAsync(replace: true);
        }
        catch (Exception ex)
        {
            PlaylistCommentStatus = $"发表评论失败：{ex.Message}";
        }
        finally
        {
            IsSendingPlaylistComment = false;
        }
    }

    [RelayCommand]
    private async Task SaveEditAsync()
    {
        if (!CanManage || _editablePlaylist is null) return;
        var name = EditName.Trim();
        if (name.Length == 0)
        {
            StatusMessage = "歌单名称不能为空";
            return;
        }
        IsManaging = true;
        try
        {
            var context = await RequireEditableAsync();
            await PlaylistManagementService.UpdateAsync(context, name, EditIntro.Trim());
            _updatedTitle = name;
            _updatedIntro = EditIntro.Trim();
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Intro));
            IsEditorOpen = false;
            StatusMessage = "歌单信息已保存";
            ShellNavigationService.Instance.RefreshPlaylists();
        }
        catch (Exception ex)
        {
            StatusMessage = $"保存失败：{ex.Message}";
        }
        finally
        {
            IsManaging = false;
        }
    }

    [RelayCommand]
    private async Task DeletePlaylistAsync()
    {
        if (!CanManage || _editablePlaylist is null) return;
        IsManaging = true;
        try
        {
            var context = await RequireEditableAsync();
            var response = await MusicService.Client.InvokeRouteAsync("/playlist/del",
                new Dictionary<string, object?> { ["listid"] = context.Playlist.Listid!.Value });
            MusicService.EnsureResponseSuccess(response, "删除歌单失败");
            ShellNavigationService.Instance.RefreshPlaylists();
            ShellNavigationService.Instance.ShowToast("歌单已删除");
            ShellNavigationService.Instance.GoBack();
        }
        catch (Exception ex)
        {
            StatusMessage = $"删除歌单失败：{ex.Message}";
        }
        finally
        {
            IsManaging = false;
        }
    }

    [RelayCommand]
    private void OpenCoverEditor()
    {
        if (!CanManage) return;
        CoverStatusMessage = string.Empty;
        IsCoverPreviewOpen = true;
    }

    [RelayCommand]
    private async Task SelectCoverAsync()
    {
        if (!CanManage || !IsCoverPreviewOpen) return;
        CoverStatusMessage = string.Empty;
        IsManaging = true;
        try
        {
            var storageProvider = _storageProvider;
            if (storageProvider is null || !storageProvider.CanOpen)
                throw new InvalidOperationException("当前界面无法打开文件选择器");
            var picked = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择歌单封面（最大 10 MB）",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("图片") { Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.webp" } } }
            });
            using var file = picked.FirstOrDefault();
            if (file is null) return;
            var extension = Path.GetExtension(file.Name).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(extension))
                throw new InvalidDataException("请选择 JPG、PNG 或 WebP 图片");
            const int maxSize = 10 * 1024 * 1024;
            var properties = await file.GetBasicPropertiesAsync();
            if (properties.Size is > maxSize) throw new InvalidDataException("封面不能超过 10 MB");
            using var stream = await file.OpenReadAsync();
            using var memory = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer)) > 0)
            {
                if (memory.Length + read > maxSize) throw new InvalidDataException("封面不能超过 10 MB");
                await memory.WriteAsync(buffer.AsMemory(0, read));
            }

            var coverBytes = memory.ToArray();
            using var previewStream = new MemoryStream(coverBytes);
            var preview = new Bitmap(previewStream);
            var oldPreview = PendingCoverPreview;
            _pendingCoverBytes = coverBytes;
            PendingCoverPreview = preview;
            oldPreview?.Dispose();
            CropZoom = 1;
            CropOffsetX = 0.5;
            CropOffsetY = 0.5;
            CoverStatusMessage = "图片已选中，确认后开始上传。";
            StatusMessage = "请预览所选图片，确认后替换歌单封面";
        }
        catch (Exception ex)
        {
            CoverStatusMessage = $"选择封面失败：{ex.GetBaseException().Message}";
            StatusMessage = $"选择封面失败：{ex.Message}";
        }
        finally
        {
            IsManaging = false;
        }
    }

    [RelayCommand]
    private void CancelCoverPreview()
    {
        if (IsManaging) return;
        ClearPendingCover();
        CoverStatusMessage = string.Empty;
    }

    [RelayCommand]
    private async Task ConfirmCoverAsync()
    {
        if (!IsCoverPreviewOpen)
            return;
        var sourceBytes = _pendingCoverBytes;
        if (sourceBytes is null || PendingCoverPreview is null)
        {
            CoverStatusMessage = "请先选择一张图片。";
            return;
        }
        if (!CanManage)
        {
            CoverStatusMessage = "歌单正在处理中，请稍后重试。";
            return;
        }

        IsManaging = true;
        var coverAssociated = false;
        try
        {
            var context = await RequireEditableAsync();
            var uploadBytes = CropAndResizeCover(sourceBytes, CropZoom, CropOffsetX, CropOffsetY);
            CoverStatusMessage = $"正在上传封面（{uploadBytes.Length / 1024:N0} KB）…";
            StatusMessage = "正在处理并上传封面";
            var response = await MusicService.Client.InvokeRouteAsync("/playlist/pic/upload", new Dictionary<string, object?>
            {
                ["data"] = uploadBytes, ["extendName"] = ".jpg"
            });
            MusicService.EnsureResponseSuccess(response, "上传封面失败");
            using var json = response.TryParseJson();
            string? cover = null;
            if (json is not null && json.RootElement.TryGetProperty("FileName", out var names))
            {
                if (names.ValueKind == System.Text.Json.JsonValueKind.String)
                    cover = names.GetString();
                else if (names.ValueKind == System.Text.Json.JsonValueKind.Array &&
                    names.GetArrayLength() > 0 && names[0].ValueKind == System.Text.Json.JsonValueKind.String)
                    cover = names[0].GetString();
            }
            if (string.IsNullOrWhiteSpace(cover))
                throw new InvalidDataException("封面上传未返回文件名");
            context = await RequireEditableAsync();
            var update = await MusicService.Client.InvokeRouteAsync("/playlist/update", new Dictionary<string, object?>
            {
                ["listid"] = context.Playlist.Listid, ["total_ver"] = context.TotalVersion,
                ["type"] = context.Playlist.Type, ["sort"] = context.Playlist.Sort,
                ["tags"] = context.Playlist.Tags, ["intro"] = context.Playlist.Intro,
                ["pic"] = "custom/" + cover
            });
            MusicService.EnsureResponseSuccess(update, "封面已上传，但关联歌单失败");
            coverAssociated = true;
            ClearPendingCover();
            ShellNavigationService.Instance.RefreshPlaylists();
            var refreshed = await RequireEditableAsync();
            _updatedCover = refreshed.Playlist.Pic;
            OnPropertyChanged(nameof(CoverUrl));
            CoverStatusMessage = "封面替换成功。";
            StatusMessage = "封面更新请求已完成，已重新同步歌单封面";
        }
        catch (Exception ex)
        {
            CoverStatusMessage = coverAssociated
                ? $"封面已替换，但重新同步失败，请刷新确认：{ex.GetBaseException().Message}"
                : $"封面替换失败：{ex.GetBaseException().Message}";
            StatusMessage = coverAssociated
                ? $"封面更新请求已提交，但重新同步失败，请刷新确认：{ex.Message}"
                : $"封面更新失败：{ex.Message}";
        }
        finally
        {
            IsManaging = false;
        }
    }

    private static byte[] CropAndResizeCover(byte[] sourceBytes, double zoom, double offsetX, double offsetY)
    {
        using var source = SKBitmap.Decode(sourceBytes);
        if (source is null || source.Width <= 0 || source.Height <= 0)
            throw new InvalidDataException("无法读取所选图片");

        var side = Math.Min(source.Width, source.Height) / (float)Math.Clamp(zoom, 1, 4);
        var sourceRect = new SKRect(
            (source.Width - side) * (float)Math.Clamp(offsetX, 0, 1),
            (source.Height - side) * (float)Math.Clamp(offsetY, 0, 1),
            0,
            0);
        sourceRect.Right = sourceRect.Left + side;
        sourceRect.Bottom = sourceRect.Top + side;

        using var sourceImage = SKImage.FromBitmap(source);
        const int targetSize = 1024 * 1024;
        foreach (var outputSize in new[] { 800, 640, 512 })
        {
            using var surface = SKSurface.Create(new SKImageInfo(
                outputSize, outputSize, SKColorType.Rgba8888, SKAlphaType.Opaque));
            if (surface is null)
                throw new InvalidOperationException("无法创建封面图片");

            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);
            canvas.DrawImage(sourceImage, sourceRect, new SKRect(0, 0, outputSize, outputSize),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

            using var image = surface.Snapshot();
            foreach (var quality in new[] { 88, 80, 72, 64 })
            {
                using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, quality);
                if (encoded is null || encoded.Size == 0)
                    throw new InvalidDataException("封面图片压缩失败");
                if (encoded.Size <= targetSize)
                    return encoded.ToArray();
            }
        }

        throw new InvalidDataException("压缩后的封面仍超过 1 MB，请调整图片后重试");
    }

    private void ClearPendingCover()
    {
        _pendingCoverBytes = null;
        IsCoverPreviewOpen = false;
        var preview = PendingCoverPreview;
        PendingCoverPreview = null;
        preview?.Dispose();
        CropZoom = 1;
        CropOffsetX = 0.5;
        CropOffsetY = 0.5;
    }

    [RelayCommand]
    private async Task RemoveSongAsync(KugouSong song)
    {
        if (!CanManage || song is null) return;
        if (song.FileId is not > 0)
        {
            StatusMessage = "歌曲缺少歌单文件 ID，无法安全移除";
            return;
        }
        IsManaging = true;
        try
        {
            var context = await RequireEditableAsync();
            var response = await MusicService.DeleteSongsFromPlaylistAsync(context.Playlist.Listid!.Value,
                new[] { song.FileId.Value }, listVersion: _listVersion);
            MusicService.EnsureResponseSuccess(response, "移除歌曲失败");
            // Removing a song changes pagination offsets, so reload rather than continuing an old page.
            await LoadSongsAsync();
            if (!_lastLoadSucceeded)
                StatusMessage = "歌曲已移除，但列表刷新未完成，请重新打开歌单";
            else if (Songs.Any(item => item.FileId == song.FileId))
                StatusMessage = "移除请求已接受，但刷新后歌曲仍在列表中，请稍后刷新确认";
            else
                StatusMessage = "移除请求已完成，列表已刷新";
            ShellNavigationService.Instance.RefreshPlaylists();
        }
        catch (Exception ex)
        {
            StatusMessage = $"移除失败：{ex.Message}";
        }
        finally
        {
            IsManaging = false;
        }
    }

    private async Task<EditablePlaylist> RequireEditableAsync()
    {
        if (_editablePlaylist is null) throw new InvalidOperationException("当前歌单不可编辑");
        PlaylistManagementService.EnsureCurrentAccount(_editablePlaylist);
        _editablePlaylist = await PlaylistManagementService.FindEditableAsync(Playlist);
        OnPropertyChanged(nameof(CanManage));
        return _editablePlaylist ?? throw new InvalidOperationException("无法确认歌单属于当前账号");
    }

    private void ApplyMetadata(KugouPlaylist playlist)
    {
        _updatedTitle = playlist.Name;
        _updatedIntro = playlist.Intro;
        _updatedCover = playlist.Pic;
        _songCount = playlist.Count;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Intro));
        OnPropertyChanged(nameof(CoverUrl));
        OnPropertyChanged(nameof(MetaText));
    }

    [RelayCommand]
    private async Task ShareAsync()
    {
        try
        {
            var id = Playlist.GlobalCollectionId ?? Playlist.ListCreateGid;
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException("歌单缺少全局分享 ID，无法生成链接");
            ShareUrl = KugouLiteClient.BuildPlaylistShareUrl(id, _editablePlaylist is not null,
                _editablePlaylist?.UserId ?? Playlist.ListCreateUserid?.ToString());
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { Clipboard: { } clipboard } })
            {
                await clipboard.SetTextAsync(ShareUrl);
                StatusMessage = "歌单分享链接已复制";
            }
            else
            {
                StatusMessage = "分享链接已生成，请复制下方链接";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"分享失败：{ex.Message}";
        }
    }

    private void RebuildPageItems()
    {
        PageItems.Clear();
        PageItems.Add(PlaylistDetailHeaderSection.Instance);
        foreach (var song in Songs)
        {
            PageItems.Add(song);
        }
        if (CanLoadMore)
        {
            PageItems.Add(PlaylistLoadMoreSentinel.Instance);
        }
    }

    private void AppendToPageItems(IEnumerable<KugouSong> newSongs)
    {
        if (PageItems.LastOrDefault() is PlaylistLoadMoreSentinel)
        {
            PageItems.RemoveAt(PageItems.Count - 1);
        }
        foreach (var song in newSongs)
        {
            PageItems.Add(song);
        }
        if (CanLoadMore)
        {
            PageItems.Add(PlaylistLoadMoreSentinel.Instance);
        }
    }
}
