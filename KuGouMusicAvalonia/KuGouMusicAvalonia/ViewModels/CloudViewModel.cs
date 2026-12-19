using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using LuminaUI.Services;

namespace KuGouMusicAvalonia.ViewModels;

public sealed class CloudHeaderSection
{
    public static CloudHeaderSection Instance { get; } = new();
    private CloudHeaderSection() { }
}

public sealed class CloudLoadMoreSection
{
    public static CloudLoadMoreSection Instance { get; } = new();
    private CloudLoadMoreSection() { }
}

public partial class CloudViewModel : ViewModelBase
{
    private const int PageSize = 60;
    private const long MaxAudioFileSizeBytes = 100 * 1024 * 1024;
    private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "mp3", "flac", "m4a", "aac", "wav", "ogg", "opus", "wma"
    };
    private int _currentPage;
    private bool _lastRefreshSucceeded;

    public ObservableCollection<object> PageItems { get; } = new();
    public ObservableCollection<KugouSong> Songs { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private bool _isLoadingMore;

    [ObservableProperty]
    private string _statusMessage = "正在加载云盘/收藏";

    [ObservableProperty]
    private string _songCountText = "0 首歌曲";

    [ObservableProperty]
    private bool _isUploading;

    [ObservableProperty]
    private bool _isMatching;

    [ObservableProperty]
    private bool _isDeletingSong;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private int _totalCount;

    public bool CanLoadMore => !IsLoading && !IsLoadingMore && TotalCount > Songs.Count;

    public CloudViewModel()
    {
        PageItems.Add(CloudHeaderSection.Instance);
    }

    [RelayCommand]
    private void Back()
    {
        ShellNavigationService.Instance.GoBack();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        _lastRefreshSucceeded = false;
        if (IsLoading)
        {
            return;
        }

        var previousSongs = Songs.ToArray();
        var previousTotal = TotalCount;
        var previousPage = _currentPage;
        IsLoading = true;
        StatusMessage = "正在加载云盘/收藏";
        Songs.Clear();
        TotalCount = 0;
        _currentPage = 0;
        RebuildPageItems();

        try
        {
            if (!MusicService.Client.GetLoginState().IsLoggedIn)
            {
                StatusMessage = "登录后可查看云盘/收藏";
                SongCountText = "0 首歌曲";
                return;
            }

            await LoadPageAsync(1);
            _lastRefreshSucceeded = true;
            StatusMessage = Songs.Count > 0 ? "云盘/收藏已同步" : "云盘/收藏暂无内容";
            UpdateSongCountText();
        }
        catch (Exception ex)
        {
            Songs.Clear();
            foreach (var song in previousSongs)
            {
                Songs.Add(song);
            }
            TotalCount = previousTotal;
            _currentPage = previousPage;
            StatusMessage = $"云盘/收藏加载失败：{ex.Message}";
            UpdateSongCountText();
        }
        finally
        {
            IsLoading = false;
            RebuildPageItems();
        }
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (!CanLoadMore)
        {
            return;
        }

        IsLoadingMore = true;
        StatusMessage = "正在加载更多云盘/收藏";

        try
        {
            await LoadPageAsync(_currentPage + 1);
            StatusMessage = "云盘/收藏已同步";
            UpdateSongCountText();
        }
        catch (Exception ex)
        {
            StatusMessage = $"加载更多失败：{ex.Message}";
        }
        finally
        {
            IsLoadingMore = false;
            RebuildPageItems();
        }
    }

    [RelayCommand]
    private async Task PlaySongAsync(KugouSong song)
    {
        if (song is null)
        {
            return;
        }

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
    private async Task PlayAllAsync()
    {
        if (Songs.Count > 0)
        {
            await PlayerService.Instance.PlayQueueAsync(Songs.ToList(), 0, "云盘/收藏", replaceQueue: true);
        }
    }

    [RelayCommand]
    private async Task MatchLocalAudioAsync()
    {
        if (IsMatching || IsUploading || IsDeletingSong) return;
        if (!MusicService.IsLoggedIn)
        {
            StatusMessage = "请先登录，再匹配本地音频";
            return;
        }

        IsMatching = true;
        try
        {
            var file = await PickAudioFileAsync();
            if (file is null) return;
            StatusMessage = $"正在匹配「{file.Name}」；仅发送音频指纹，不会上传文件";
            var hash = Convert.ToHexString(MD5.HashData(file.Data)).ToLowerInvariant();
            var response = await MusicService.Client.InvokeRouteAsync(
                "/user/cloud/match",
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["hash"] = hash
                });
            MusicService.EnsureResponseSuccess(response, "匹配云盘歌曲失败");

            using var json = response.TryParseJson();
            if (json is not null &&
                json.RootElement.TryGetProperty("match", out var match) &&
                match.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var name = ReadJsonString(match, "audio_name");
                var artist = ReadJsonString(match, "author_name");
                var matchedSong = string.Join(" - ", new[] { artist, name }.Where(value => !string.IsNullOrWhiteSpace(value)));
                StatusMessage = string.IsNullOrWhiteSpace(matchedSong)
                    ? $"「{file.Name}」已匹配到云端歌曲"
                    : $"匹配成功：{matchedSong}";
            }
            else
            {
                StatusMessage = $"未找到「{file.Name}」对应的云端歌曲";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"匹配失败：{ex.Message}";
        }
        finally
        {
            IsMatching = false;
        }
    }

    [RelayCommand]
    private async Task UploadAudioAsync()
    {
        if (IsMatching || IsUploading || IsDeletingSong) return;
        if (!MusicService.IsLoggedIn)
        {
            StatusMessage = "请先登录，再上传到云盘";
            return;
        }

        IsUploading = true;
        try
        {
            var file = await PickAudioFileAsync();
            if (file is null) return;
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            {
                StatusMessage = "当前平台不支持本地音频上传";
                return;
            }

            var confirmed = await LuminaDialogService.Instance.ShowConfirmAsync(
                window,
                "上传音频到酷狗云盘",
                $"将“{file.Name}”上传至你的酷狗账号云盘（最大 100 MB）。请确认你有权上传该文件。",
                "上传",
                "取消");
            if (!confirmed) return;

            StatusMessage = $"正在上传「{file.Name}」";
            var response = await MusicService.Client.InvokeRouteAsync(
                "/user/cloud/upload",
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["data"] = file.Data,
                    ["track_name"] = Path.GetFileNameWithoutExtension(file.Name),
                    ["extendname"] = file.Extension,
                    ["auto_match"] = true
                });
            MusicService.EnsureResponseSuccess(response, "上传云盘歌曲失败");
            var uploadedHashes = ReadUploadHashes(response);
            await RefreshAsync();
            if (!_lastRefreshSucceeded)
            {
                StatusMessage = $"上传接口返回成功，但云盘刷新失败，无法确认是否已入库：{StatusMessage}";
            }
            else if (Songs.Any(song => uploadedHashes.Contains(song.Hash)))
            {
                StatusMessage = $"「{file.Name}」已上传并在云盘列表中确认";
            }
            else
            {
                StatusMessage = $"上传接口返回成功，但刷新后云盘列表未找到「{file.Name}」，尚无法确认已入库；请稍后再刷新";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"上传失败：{ex.Message}";
        }
        finally
        {
            IsUploading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteSongAsync(KugouSong song)
    {
        if (IsMatching || IsUploading || IsDeletingSong || song is null) return;
        if (!MusicService.IsLoggedIn)
        {
            StatusMessage = "请先登录，再删除云盘歌曲";
            return;
        }
        if (song.FileId is not > 0)
        {
            StatusMessage = "缺少云盘文件 ID，无法安全删除";
            return;
        }
        IsDeletingSong = true;
        try
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            {
                StatusMessage = "当前平台不支持云盘删除";
                return;
            }

            var confirmed = await LuminaDialogService.Instance.ShowConfirmAsync(
                window,
                "从云盘删除歌曲？",
                $"将从你的酷狗云盘中删除“{song.Title}”。此操作无法撤销。",
                "删除",
                "取消");
            if (!confirmed) return;

            var response = await MusicService.Client.InvokeRouteAsync(
                "/user/cloud/del",
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["fileid"] = song.FileId.Value,
                    ["album_audio_id"] = song.MixSongId
                });
            MusicService.EnsureResponseSuccess(response, "删除云盘歌曲失败");
            Songs.Remove(song);
            TotalCount = Math.Max(0, TotalCount - 1);
            UpdateSongCountText();
            RebuildPageItems();
            StatusMessage = $"已从云盘删除「{song.Title}」";
        }
        catch (Exception ex)
        {
            StatusMessage = $"删除失败：{ex.Message}";
        }
        finally
        {
            IsDeletingSong = false;
        }
    }

    private static async Task<SelectedAudioFile?> PickAudioFileAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
        {
            throw new InvalidOperationException("当前平台不支持本地音频文件选择");
        }

        var picked = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择音频文件",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("音频文件")
                {
                    Patterns = new[] { "*.mp3", "*.flac", "*.m4a", "*.aac", "*.wav", "*.ogg", "*.opus", "*.wma" }
                }
            }
        });
        var file = picked.FirstOrDefault();
        if (file is null) return null;

        var extension = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
        if (!SupportedAudioExtensions.Contains(extension))
        {
            throw new InvalidDataException("不支持此音频格式");
        }

        var properties = await file.GetBasicPropertiesAsync();
        if (properties.Size is > (ulong)MaxAudioFileSizeBytes)
        {
            throw new InvalidDataException("音频文件超过 100 MB 限制");
        }

        using var stream = await file.OpenReadAsync();
        if (stream.CanSeek && stream.Length > MaxAudioFileSizeBytes)
        {
            throw new InvalidDataException("音频文件超过 100 MB 限制");
        }

        using var contents = new MemoryStream();
        var buffer = new byte[81920];
        long totalBytes = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            totalBytes += read;
            if (totalBytes > MaxAudioFileSizeBytes)
            {
                throw new InvalidDataException("音频文件超过 100 MB 限制");
            }
            contents.Write(buffer, 0, read);
        }

        if (totalBytes == 0)
        {
            throw new InvalidDataException("音频文件为空");
        }
        return new SelectedAudioFile(file.Name, extension, contents.ToArray());
    }

    private static string ReadJsonString(System.Text.Json.JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static HashSet<string> ReadUploadHashes(KugouResponse response)
    {
        using var json = response.TryParseJson();
        if (json is null || json.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            throw new InvalidDataException("酷狗未返回明确的云盘上传成功结果");
        }

        var root = json.RootElement;
        var hasSuccessStatus = root.TryGetProperty("status", out var status) &&
            ((status.ValueKind == System.Text.Json.JsonValueKind.Number && status.TryGetInt32(out var numericStatus) && numericStatus == 1) ||
             (status.ValueKind == System.Text.Json.JsonValueKind.String && status.GetString() == "1"));
        if (!hasSuccessStatus ||
            !root.TryGetProperty("uploadInfo", out var uploadInfo) ||
            uploadInfo.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            throw new InvalidDataException("酷狗未返回明确的云盘上传成功结果");
        }

        return new[]
            {
                ReadJsonString(uploadInfo, "hash"),
                ReadJsonString(uploadInfo, "local_hash"),
                ReadJsonString(uploadInfo, "hash_std")
            }
            .Where(hash => !string.IsNullOrWhiteSpace(hash))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record SelectedAudioFile(string Name, string Extension, byte[] Data);

    private async Task LoadPageAsync(int page)
    {
        var result = await MusicService.Client.GetUserCloudTypedAsync(page: page, pageSize: PageSize);
        MusicService.EnsureResponseSuccess(result.Raw, "获取云盘歌曲失败");
        TotalCount = result.Total > 0 ? result.Total : Songs.Count + result.Items.Count;
        foreach (var song in result.Items)
        {
            Songs.Add(song);
        }

        _currentPage = page;
    }

    private void RebuildPageItems()
    {
        PageItems.Clear();
        PageItems.Add(CloudHeaderSection.Instance);
        foreach (var song in Songs)
        {
            PageItems.Add(song);
        }

        if (CanLoadMore)
        {
            PageItems.Add(CloudLoadMoreSection.Instance);
        }
    }

    private void UpdateSongCountText()
    {
        SongCountText = TotalCount > Songs.Count
            ? $"{Songs.Count}/{TotalCount} 首歌曲"
            : $"{Songs.Count} 首歌曲";
    }
}
