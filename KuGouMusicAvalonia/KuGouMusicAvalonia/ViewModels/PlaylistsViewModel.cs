using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed class PlaylistsHeaderSection
{
    public static PlaylistsHeaderSection Instance { get; } = new();

    private PlaylistsHeaderSection()
    {
    }
}

public sealed class PlaylistsFooterSection
{
    public static PlaylistsFooterSection Instance { get; } = new();

    private PlaylistsFooterSection()
    {
    }
}

public sealed class PlaylistCardRow
{
    public PlaylistCardRow(IReadOnlyList<KugouPlaylist> playlists)
    {
        Playlists = playlists;
    }

    public IReadOnlyList<KugouPlaylist> Playlists { get; }
}

public partial class PlaylistsViewModel : ViewModelBase
{
    private int _playlistCardsPerRow = 4;

    [ObservableProperty]
    private ObservableCollection<KugouPlaylist> _playlists = new();

    [ObservableProperty]
    private ObservableCollection<KugouPlaylist> _userPlaylists = new();

    public ObservableCollection<object> PageItems { get; } = new();

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isLoadingMore;

    private const int PlaylistFetchSize = 120;
    private const int PlaylistBatchSize = 24;
    private readonly List<KugouPlaylist> _allPlaylists = new();

    public bool CanLoadMore => !IsLoading && !IsLoadingMore && Playlists.Count < _allPlaylists.Count;

    [ObservableProperty]
    private bool _isUserPlaylistsLoading;

    [ObservableProperty]
    private bool _isCreatingPlaylist;

    [ObservableProperty]
    private string _statusMessage = "正在加载精选歌单";

    [ObservableProperty]
    private string _newPlaylistName = string.Empty;

    [ObservableProperty]
    private bool _createPlaylistFromQueue = true;

    [ObservableProperty]
    private string _userPlaylistStatusMessage = "登录后可同步自己的歌单";

    [ObservableProperty]
    private string _importUrl = string.Empty;

    [ObservableProperty]
    private string _importTaskIds = string.Empty;

    [ObservableProperty]
    private string _importStatus = "粘贴歌单分享链接，提交到酷狗导入；任务提交不代表导入完成";

    [ObservableProperty]
    private bool _isImportBusy;

    private string? _importUserId;

    public PlaylistsViewModel()
    {
        RebuildPageItems();
        _ = LoadDataAsync();
        ShellNavigationService.Instance.PlaylistsRefreshRequested += () =>
        {
            _ = LoadUserPlaylistsAsync();
        };
    }

    public void SetPlaylistCardsPerRow(int cardsPerRow)
    {
        var normalizedCount = System.Math.Max(1, cardsPerRow);
        if (_playlistCardsPerRow == normalizedCount)
        {
            return;
        }

        _playlistCardsPerRow = normalizedCount;
        RebuildPageItems();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanLoadMore));
    }

    partial void OnIsLoadingMoreChanged(bool value)
    {
        OnPropertyChanged(nameof(CanLoadMore));
    }

    [RelayCommand]
    private async Task LoadDataAsync()
    {
        if (IsLoading) return;
        IsLoading = true;

        try
        {
            var result = await MusicService.Client.GetTopPlaylistsTypedAsync(categoryId: 0, page: 1, pageSize: PlaylistFetchSize);
            Playlists.Clear();
            _allPlaylists.Clear();
            if (result?.Items != null)
            {
                _allPlaylists.AddRange(result.Items.Where(p => p != null));
            }

            AddNextPlaylistBatch();

            if (_allPlaylists.Count == 0)
            {
                UseDemoData();
                StatusMessage = "接口暂时无内容，已展示示例歌单";
                await LoadUserPlaylistsAsync();
                return;
            }

            StatusMessage = "歌单已同步";
            await LoadUserPlaylistsAsync();
        }
        catch (System.Exception ex)
        {
            UseDemoData();
            StatusMessage = $"接口加载失败，已展示示例歌单：{ex.Message}";
            await LoadUserPlaylistsAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void LoadMore()
    {
        if (!CanLoadMore) return;
        IsLoadingMore = true;

        try
        {
            AddNextPlaylistBatch();
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    private void AddNextPlaylistBatch()
    {
        var nextPlaylists = _allPlaylists.Skip(Playlists.Count).Take(PlaylistBatchSize).ToArray();
        foreach (var playlist in nextPlaylists)
        {
            Playlists.Add(playlist);
        }

        RebuildPageItems();
        OnPropertyChanged(nameof(CanLoadMore));
    }

    private void UseDemoData()
    {
        Playlists.Clear();
        _allPlaylists.Clear();
        foreach (var playlist in DemoMusicData.Playlists)
        {
            _allPlaylists.Add(playlist);
        }

        AddNextPlaylistBatch();
    }

    private void RebuildPageItems()
    {
        PageItems.Clear();
        PageItems.Add(PlaylistsHeaderSection.Instance);

        foreach (var row in Playlists.Chunk(_playlistCardsPerRow))
        {
            PageItems.Add(new PlaylistCardRow(row));
        }

        PageItems.Add(PlaylistsFooterSection.Instance);
    }



    [ObservableProperty]
    private ObservableCollection<KugouYouthChannel> _youthChannels = new();

    [ObservableProperty]
    private bool _isChannelsLoading;

    [ObservableProperty]
    private string _channelsStatus = string.Empty;

    [RelayCommand]
    private async Task LoadChannelsAsync()
    {
        if (IsChannelsLoading) return;
        if (!MusicService.IsLoggedIn)
        {
            ChannelsStatus = "登录后可查看已订阅的 Youth 频道";
            return;
        }

        IsChannelsLoading = true;
        ChannelsStatus = "正在加载...";
        YouthChannels.Clear();

        try
        {
            var response = await MusicService.Client.YouthChannelAllAsync(page: 1, pageSize: 50);
            if (MusicService.TryGetResponseError(response, out var errorMessage, out _, out _))
            {
                ChannelsStatus = $"加载失败：{errorMessage}";
            }
            else
            {
                using var doc = response.TryParseJson();
                if (doc is null)
                {
                    ChannelsStatus = "响应解析失败";
                }
                else
                {
                    var items = ExtractYouthChannels(doc.RootElement);
                    foreach (var channel in items)
                    {
                        YouthChannels.Add(channel);
                    }
                    ChannelsStatus = YouthChannels.Count > 0
                        ? $"已订阅 {YouthChannels.Count} 个频道"
                        : "暂无订阅，可在官方酷狗概念版中订阅频道";
                }
            }
        }
        catch (System.Exception ex)
        {
            ChannelsStatus = $"加载失败：{ex.Message}";
        }
        finally
        {
            IsChannelsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SubscribeChannelAsync(KugouYouthChannel channel)
    {
        if (channel is null || string.IsNullOrWhiteSpace(channel.Id)) return;
        try
        {
            var response = await MusicService.Client.YouthChannelSubscribeAsync(channel.Id);
            MusicService.EnsureResponseSuccess(response, "酷狗接口返回错误");
            channel.IsSubscribed = true;
            ChannelsStatus = $"已订阅「{channel.Name}」";
        }
        catch (System.Exception ex)
        {
            ChannelsStatus = $"订阅失败：{ex.Message}";
        }
    }

    [RelayCommand]
    private async Task UnsubscribeChannelAsync(KugouYouthChannel channel)
    {
        if (channel is null || string.IsNullOrWhiteSpace(channel.Id)) return;
        try
        {
            var response = await MusicService.Client.YouthChannelUnsubscribeAsync(channel.Id);
            MusicService.EnsureResponseSuccess(response, "酷狗接口返回错误");
            channel.IsSubscribed = false;
            YouthChannels.Remove(channel);
            ChannelsStatus = $"已取消订阅「{channel.Name}」";
        }
        catch (System.Exception ex)
        {
            ChannelsStatus = $"取消订阅失败：{ex.Message}";
        }
    }

    private static List<KugouYouthChannel> ExtractYouthChannels(System.Text.Json.JsonElement root)
    {
        var result = new List<KugouYouthChannel>();
        if (root.ValueKind != System.Text.Json.JsonValueKind.Object) return result;

        var data = root.TryGetProperty("data", out var value) ? value : root;
        var items = data.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Array => data,
            System.Text.Json.JsonValueKind.Object => TryGetArray(data, "list", "items", "channels"),
            _ => default
        };

        if (items.ValueKind != System.Text.Json.JsonValueKind.Array) return result;

        foreach (var item in items.EnumerateArray())
        {
            var channel = KugouYouthChannel.FromJson(item);
            if (channel is not null) result.Add(channel);
        }
        return result;
    }

    private static System.Text.Json.JsonElement TryGetArray(System.Text.Json.JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (obj.TryGetProperty(name, out var arr) && arr.ValueKind == System.Text.Json.JsonValueKind.Array)
                return arr;
        }
        return default;
    }

    [RelayCommand]
    private void OpenPlaylist(KugouPlaylist playlist)
    {
        if (playlist is null) return;
        ShellNavigationService.Instance.OpenPlaylistDetail(playlist);
    }

    [RelayCommand]
    public async Task LoadUserPlaylistsAsync()
    {
        if (IsUserPlaylistsLoading) return;

        if (!MusicService.IsLoggedIn)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                UserPlaylists.Clear();
                UserPlaylistStatusMessage = "登录后可查看和创建自己的歌单";
            });
            return;
        }

        IsUserPlaylistsLoading = true;
        UserPlaylistStatusMessage = "正在同步我的歌单";

        try
        {
            var result = await MusicService.Client.GetUserPlaylistsTypedAsync(page: 1, pageSize: 40);
            MusicService.EnsureResponseSuccess(result.Raw, "同步我的歌单失败");
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                UserPlaylists.Clear();
                foreach (var playlist in result.Items)
                {
                    UserPlaylists.Add(playlist);
                }

                UserPlaylistStatusMessage = UserPlaylists.Count > 0 ? $"已同步 {UserPlaylists.Count} 个歌单" : "还没有同步到自己的歌单";
            });
        }
        catch (System.Exception ex)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                UserPlaylistStatusMessage = $"我的歌单同步失败：{ex.Message}";
            });
        }
        finally
        {
            IsUserPlaylistsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ImportPlaylistAsync()
    {
        if (IsImportBusy) return;
        if (!MusicService.IsLoggedIn)
        {
            ImportStatus = "请先登录，再导入歌单";
            return;
        }
        if (!Uri.TryCreate(ImportUrl.Trim(), UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(url.UserInfo))
        {
            ImportStatus = "请输入完整的 HTTP/HTTPS 歌单分享链接";
            return;
        }

        IsImportBusy = true;
        try
        {
            var userId = MusicService.Client.CookieStore.Get("userid");
            if (!MusicService.IsLoggedIn || MusicService.Client.CookieStore.Get("userid") != userId)
                throw new InvalidOperationException("账号已变化，请重新提交");
            ImportStatus = "正在提交导入任务";
            var response = await MusicService.Client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
            {
                ["operation"] = "add_task",
                ["url"] = url.AbsoluteUri,
                ["task_type"] = 0,
                ["source"] = 3
            });
            MusicService.EnsureResponseSuccess(response, "提交导入任务失败");
            using var json = response.TryParseJson();
            var root = json?.RootElement ?? default;
            var data = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var value) ? value : root;
            var id = ReadImportValue(data, "task_id", "id");
            _importUserId = userId;
            ImportTaskIds = long.TryParse(id, out var taskId) && taskId > 0 ? id : string.Empty;
            ImportStatus = ImportTaskIds.Length > 0
                ? $"任务 {ImportTaskIds} 已提交，尚未确认导入完成；点击查询进度"
                : "接口已接受导入请求，但未返回可查询的任务 ID；请稍后刷新我的歌单确认，勿重复提交";
        }
        catch (Exception ex)
        {
            ImportStatus = $"导入失败：{ex.Message}";
        }
        finally
        {
            IsImportBusy = false;
        }
    }

    [RelayCommand]
    private async Task CheckImportAsync()
    {
        if (IsImportBusy) return;
        if (!MusicService.IsLoggedIn || _importUserId is not null && _importUserId != MusicService.Client.CookieStore.Get("userid"))
        {
            ImportStatus = "请使用提交任务时的账号登录后再查询";
            return;
        }
        var ids = ImportTaskIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (ids.Length is 0 or > 20 || ids.Any(id => !long.TryParse(id, out var number) || number <= 0))
        {
            ImportStatus = "请输入有效的任务 ID（最多 20 个，以逗号分隔）";
            return;
        }
        IsImportBusy = true;
        try
        {
            var response = await MusicService.Client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
            {
                ["operation"] = "query_task_status",
                ["ids"] = string.Join(",", ids)
            });
            MusicService.EnsureResponseSuccess(response, "查询导入进度失败");
            using var json = response.TryParseJson();
            if (json is null || !json.RootElement.TryGetProperty("data", out var data))
                throw new InvalidOperationException("酷狗未返回导入任务状态");
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("list", out var list)) data = list;
            var items = data.ValueKind == JsonValueKind.Array ? data.EnumerateArray().ToArray() : new[] { data };
            var descriptions = items.Select(item =>
            {
                var id = ReadImportValue(item, "task_id", "id");
                var status = ReadImportValue(item, "status", "task_status");
                var message = ReadImportValue(item, "msg", "message", "status_desc");
                return string.Join(" ", new[] { id.Length > 0 ? $"任务 {id}" : "", status.Length > 0 ? $"状态码 {status}" : "", message }
                    .Where(text => !string.IsNullOrWhiteSpace(text)));
            }).Where(text => !string.IsNullOrWhiteSpace(text)).ToArray();
            ImportStatus = descriptions.Length > 0
                ? string.Join("；", descriptions) + "。请刷新我的歌单确认导入结果"
                : "未返回可识别的任务状态，请稍后刷新我的歌单确认";
            await LoadUserPlaylistsAsync();
        }
        catch (Exception ex)
        {
            ImportStatus = $"查询失败：{ex.Message}";
        }
        finally
        {
            IsImportBusy = false;
        }
    }

    private static string ReadImportValue(JsonElement item, params string[] names)
    {
        if (item.ValueKind != JsonValueKind.Object) return string.Empty;
        foreach (var name in names)
            if (item.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                return value.ToString();
        return string.Empty;
    }

    [RelayCommand]
    private async Task CreatePlaylistAsync()
    {
        var name = NewPlaylistName.Trim();
        if (string.IsNullOrWhiteSpace(name) || IsCreatingPlaylist)
        {
            return;
        }

        if (!MusicService.IsLoggedIn)
        {
            UserPlaylistStatusMessage = "请先在设置页登录，再创建歌单";
            return;
        }

        IsCreatingPlaylist = true;
        UserPlaylistStatusMessage = "正在创建歌单";

        try
        {
            var response = await MusicService.CreatePlaylistAsync(name);
            MusicService.EnsureResponseSuccess(response, "酷狗接口返回错误");
            int listId = 0;
            if (!MusicService.TryParsePlaylistId(response, out listId) || listId <= 0)
            {
                var userPlaylists = await MusicService.Client.GetUserPlaylistsTypedAsync(page: 1, pageSize: 40);
                var found = userPlaylists.Items.FirstOrDefault(playlist => playlist.Name == name);
                listId = found?.Listid ?? found?.OriginalId ?? found?.Id ?? 0;
            }

            if (CreatePlaylistFromQueue && listId > 0 && PlayerService.Instance.Queue.Count > 0)
            {
                var addResponse = await MusicService.AddSongsToPlaylistAsync(listId, PlayerService.Instance.Queue.ToList());
                UserPlaylistStatusMessage = MusicService.TryGetResponseError(addResponse, out var addError, out _, out _)
                    ? $"歌单已创建，但保存当前队列失败：{addError}"
                    : $"已创建歌单，并保存当前队列 {PlayerService.Instance.Queue.Count} 首";
            }
            else
            {
                UserPlaylistStatusMessage = "歌单已创建";
            }

            NewPlaylistName = string.Empty;
            await LoadUserPlaylistsAsync();
            ShellNavigationService.Instance.RefreshPlaylists();
        }
        catch (System.Exception ex)
        {
            UserPlaylistStatusMessage = $"创建歌单失败：{ex.Message}";
        }
        finally
        {
            IsCreatingPlaylist = false;
        }
    }
}

public sealed class KugouYouthChannel
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string CoverUrl { get; init; } = string.Empty;
    public int SongCount { get; init; }
    public int SubCount { get; init; }
    public bool IsSubscribed { get; set; } = true;

    public static KugouYouthChannel? FromJson(System.Text.Json.JsonElement item)
    {
        if (item.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
        var id = ReadString(item, "global_collection_id", "collection_id", "id", "channel_id");
        if (string.IsNullOrWhiteSpace(id)) return null;

        var cover = ReadString(item, "cover", "img", "pic", "collection_cover", "cover_url");
        if (!string.IsNullOrWhiteSpace(cover) && !cover.StartsWith("http"))
        {
            cover = null;
        }

        return new KugouYouthChannel
        {
            Id = id,
            Name = ReadString(item, "collection_name", "name", "title", "channel_name") ?? "未命名频道",
            CoverUrl = cover ?? string.Empty,
            SongCount = ReadInt(item, "song_count", "count", "music_count", "audio_count"),
            SubCount = ReadInt(item, "sub_count", "subscribe_count", "fans_count"),
            IsSubscribed = true
        };
    }

    private static string? ReadString(System.Text.Json.JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (obj.TryGetProperty(name, out var prop) && prop.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var val = prop.GetString();
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
        }
        return null;
    }

    private static int ReadInt(System.Text.Json.JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (obj.TryGetProperty(name, out var prop) && prop.TryGetInt32(out var val))
                return val;
        }
        return 0;
    }
}
