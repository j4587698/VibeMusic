using KuGou.Lite;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SimpleAudioPlayer;

namespace KuGouMusicAvalonia.Services;

public static class MusicService
{
    private static KugouLiteClient? _client;

    public static KugouLiteClient Client
    {
        get
        {
            if (_client == null)
            {
                _client = CreateClient();
            }
            return _client;
        }
    }

    public static void SaveSession()
    {
        LocalMusicStore.Instance.SaveCookies(new Dictionary<string, string>(Client.CookieStore.Snapshot(), StringComparer.Ordinal));
    }

    public static bool IsLoggedIn =>
        !string.IsNullOrWhiteSpace(Client.CookieStore.Get("token")) &&
        !string.IsNullOrWhiteSpace(Client.CookieStore.Get("userid")) &&
        !string.Equals(Client.CookieStore.Get("userid"), "0", StringComparison.Ordinal);

    public static bool TryGetResponseError(KugouResponse response, out string errorMessage, out int errorCode, out string eventId)
    {
        errorCode = 0;
        eventId = string.Empty;

        using var doc = response.TryParseJson();
        var root = doc?.RootElement;
        var message = root is { ValueKind: JsonValueKind.Object }
            ? ReadResponseMessage(root.Value)
            : null;

        if (root is { ValueKind: JsonValueKind.Object })
        {
            if (root.Value.TryGetProperty("data", out var dataObj) && dataObj.ValueKind == JsonValueKind.Object)
            {
                if (dataObj.TryGetProperty("eventid", out var ev) && ev.ValueKind == JsonValueKind.String)
                {
                    eventId = ev.GetString() ?? string.Empty;
                }
            }
        }

        if (!response.IsSuccessStatusCode)
        {
            errorMessage = string.IsNullOrWhiteSpace(message)
                ? $"HTTP {(int)response.StatusCode}"
                : $"HTTP {(int)response.StatusCode}：{message}";
            return true;
        }

        if (root is not { ValueKind: JsonValueKind.Object })
        {
            errorMessage = "响应格式无效";
            return true;
        }

        errorCode = ReadResponseInt(root.Value, "error_code") ?? ReadResponseInt(root.Value, "errcode") ?? 0;
        var status = ReadResponseInt(root.Value, "status");
        if (errorCode == 0 && status is not 0)
        {
            errorMessage = string.Empty;
            return false;
        }

        errorMessage = !string.IsNullOrWhiteSpace(message)
            ? message
            : errorCode switch
            {
                20002 => "请先登录或重新登录",
                20018 => "登录已过期",
                _ => $"API 错误 {errorCode}"
            };
        return true;
    }

    private static string? ReadResponseMessage(JsonElement root)
    {
        foreach (var name in new[] { "error_msg", "msg", "message", "error" })
        {
            if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static int? ReadResponseInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out number)
            ? number
            : null;
    }

    public static Task<KugouResponse> CreatePlaylistAsync(string name, bool isPrivate = false, CancellationToken cancellationToken = default)
    {
        var userId = Client.CookieStore.Get("userid") ?? "0";
        var token = Client.CookieStore.Get("token") ?? string.Empty;
        var clientTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var body = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["userid"] = userId,
            ["token"] = token,
            ["total_ver"] = 0,
            ["name"] = name,
            ["type"] = 0,
            ["source"] = 1,
            ["is_pri"] = isPrivate ? 1 : 0,
            ["list_create_userid"] = 0,
            ["list_create_listid"] = 0,
            ["list_create_gid"] = string.Empty,
            ["from_shupinmv"] = 0
        };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["last_time"] = clientTime,
            ["last_area"] = "gztx",
            ["userid"] = userId,
            ["token"] = token
        };

        return Client.RawGatewayAsync("/cloudlist.service/v5/add_list", HttpMethod.Post, parameters, body, cancellationToken: cancellationToken);
    }



    public static Task<KugouResponse> AddSongsToPlaylistAsync(int listId, IEnumerable<KugouSong> songs, CancellationToken cancellationToken = default)
    {
        var userId = Client.CookieStore.Get("userid") ?? "0";
        var token = Client.CookieStore.Get("token") ?? string.Empty;
        var clientTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var songList = songs
            .Where(song => song is not null && !string.IsNullOrWhiteSpace(song.Hash))
            .ToList();

        var resources = new List<Dictionary<string, object?>>();
        for (int i = 0; i < songList.Count; i++)
        {
            var song = songList[i];
            var fullName = !string.IsNullOrWhiteSpace(song.Artist) && !song.Title.Contains(song.Artist, StringComparison.OrdinalIgnoreCase)
                ? $"{song.Artist} - {song.Title}"
                : song.Title;

            resources.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["number"] = 1,
                ["name"] = fullName,
                ["hash"] = song.Hash,
                ["size"] = 0,
                ["sort"] = i + 1,
                ["timelen"] = song.Duration,
                ["bitrate"] = 0,
                ["album_id"] = ParseLongOrZero(song.AlbumId),
                ["mixsongid"] = song.MixSongId > 0 ? song.MixSongId : ParseLongOrZero(song.SongId)
            });
        }

        var body = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["userid"] = userId,
            ["token"] = token,
            ["listid"] = listId,
            ["list_ver"] = 0,
            ["type"] = 0,
            ["slow_upload"] = 1,
            ["scene"] = "false;null",
            ["data"] = resources.ToArray()
        };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["last_time"] = clientTime,
            ["last_area"] = "gztx",
            ["userid"] = userId,
            ["token"] = token
        };

        return Client.RawGatewayAsync("/cloudlist.service/v6/add_song", HttpMethod.Post, parameters, body, cancellationToken: cancellationToken);
    }

    public static Task<KugouResponse> DeleteSongsFromPlaylistAsync(int listId, IEnumerable<long> fileIds, CancellationToken cancellationToken = default, long listVersion = 0)
    {
        var userId = Client.CookieStore.Get("userid") ?? "0";
        var token = Client.CookieStore.Get("token") ?? string.Empty;
        var resources = fileIds
            .Where(fileId => fileId > 0)
            .Distinct()
            .Select(fileId => new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["fileid"] = fileId
            })
            .ToArray();

        var body = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["listid"] = listId,
            ["userid"] = userId,
            ["data"] = resources,
            ["type"] = 0,
            ["token"] = token,
            ["list_ver"] = listVersion
        };

        return Client.RawGatewayAsync(
            "/v4/delete_songs",
            HttpMethod.Post,
            body: body,
            headers: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["x-router"] = "cloudlist.service.kugou.com"
            },
            cancellationToken: cancellationToken);
    }

    public static async Task<KugouPlaylist?> GetFavoritePlaylistAsync(CancellationToken cancellationToken = default)
    {
        if (!IsLoggedIn)
        {
            return null;
        }

        var result = await Client.GetUserPlaylistsTypedAsync(page: 1, pageSize: 80, cancellationToken: cancellationToken).ConfigureAwait(false);
        EnsureResponseSuccess(result.Raw, "获取酷狗歌单失败");
        return result.Items.FirstOrDefault(IsFavoritePlaylist) ?? result.Items.FirstOrDefault(playlist => playlist.IsDefault == true);
    }

    public static async Task<IReadOnlyList<KugouSong>> GetFavoriteSongsAsync(CancellationToken cancellationToken = default)
    {
        var playlist = await GetFavoritePlaylistAsync(cancellationToken).ConfigureAwait(false);
        var listId = ResolvePlaylistListId(playlist);
        if (listId <= 0)
        {
            // 每个酷狗账号都有默认的“我喜欢”歌单，找不到说明数据异常，不能当作“没有收藏”处理。
            throw new InvalidOperationException("没有找到酷狗账号的我喜欢歌单");
        }

        var songs = new List<KugouSong>();
        const int pageSize = 100;
        for (var page = 1; page <= 20; page++)
        {
            var result = await Client.GetPlaylistTracksNewTypedAsync(listId.ToString(), page, pageSize, cancellationToken).ConfigureAwait(false);
            if (TryGetResponseError(result.Raw, out var pageError, out _, out _))
            {
                // 第一页失败说明整体同步失败；后续页失败时保留已拿到的数据。
                if (page == 1)
                {
                    throw new InvalidOperationException($"获取我喜欢歌曲失败：{pageError}");
                }

                break;
            }

            if (result.Items.Count == 0)
            {
                break;
            }

            songs.AddRange(result.Items);
            if (result.Total > 0 && page * pageSize >= result.Total)
            {
                break;
            }
        }

        return songs;
    }

    public static async Task AddSongToFavoritePlaylistAsync(KugouSong song, CancellationToken cancellationToken = default)
    {
        var playlist = await GetFavoritePlaylistAsync(cancellationToken).ConfigureAwait(false);
        var listId = ResolvePlaylistListId(playlist);
        if (listId <= 0)
        {
            throw new InvalidOperationException("没有找到酷狗账号的我喜欢歌单");
        }

        var response = await AddSongsToPlaylistAsync(listId, new[] { song }, cancellationToken).ConfigureAwait(false);
        EnsureResponseSuccess(response, "添加到我喜欢失败");
    }

    public static async Task RemoveSongFromFavoritePlaylistAsync(KugouSong song, CancellationToken cancellationToken = default)
    {
        var playlist = await GetFavoritePlaylistAsync(cancellationToken).ConfigureAwait(false);
        var listId = ResolvePlaylistListId(playlist);
        if (listId <= 0)
        {
            throw new InvalidOperationException("没有找到酷狗账号的我喜欢歌单");
        }

        var favoriteSong = await FindSongInPlaylistAsync(listId, song, cancellationToken).ConfigureAwait(false);
        if (favoriteSong?.FileId is not long fileId || fileId <= 0)
        {
            return;
        }

        var response = await DeleteSongsFromPlaylistAsync(listId, new[] { fileId }, cancellationToken).ConfigureAwait(false);
        EnsureResponseSuccess(response, "从我喜欢移除失败");
    }

    public static bool AutoReceiveVipBeforePlayback
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.AutoReceiveVipBeforePlayback, true);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.AutoReceiveVipBeforePlayback, value);
    }

    public static string ThemeMode
    {
        get => LocalMusicStore.Instance.GetStringSetting(LocalSettingKeys.ThemeMode, "深色");
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.ThemeMode, string.IsNullOrWhiteSpace(value) ? "深色" : value);
    }

    public static bool StreamWhileDownloading
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.StreamWhileDownloading, true);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.StreamWhileDownloading, value);
    }

    public static bool MinimizeToTrayOnClose
    {
        get => LocalMusicStore.Instance.GetBoolSetting("MinimizeToTrayOnClose", true);
        set => LocalMusicStore.Instance.SetSetting("MinimizeToTrayOnClose", value);
    }

    public static bool HasPromptedMinimizeToTray
    {
        get => LocalMusicStore.Instance.GetBoolSetting("HasPromptedMinimizeToTray", false);
        set => LocalMusicStore.Instance.SetSetting("HasPromptedMinimizeToTray", value);
    }

    public static string DownloadDirectory
    {
        get => PlatformStoragePaths.NormalizeDownloadDirectory(LocalMusicStore.Instance.GetStringSetting(LocalSettingKeys.DownloadDirectory, PlatformStoragePaths.DefaultDownloadDirectory));
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.DownloadDirectory, PlatformStoragePaths.NormalizeDownloadDirectory(value));
    }

    public static string DefaultPlaybackQuality
    {
        get => LocalMusicStore.Instance.GetStringSetting(LocalSettingKeys.DefaultPlaybackQuality, "无损 FLAC");
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.DefaultPlaybackQuality, string.IsNullOrWhiteSpace(value) ? "无损 FLAC" : value);
    }

    public static bool PreferKrc
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.PreferKrc, true);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.PreferKrc, value);
    }

    public static bool EqualizerEnabled
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.EqualizerEnabled, false);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.EqualizerEnabled, value);
    }

    public static float[] EqualizerGains
    {
        get
        {
            var raw = LocalMusicStore.Instance.GetStringSetting(LocalSettingKeys.EqualizerGains, string.Empty);
            var parts = raw.Split(',');
            if (parts.Length != AudioEqualizer.BandCount)
            {
                return new float[AudioEqualizer.BandCount];
            }

            var gains = new float[AudioEqualizer.BandCount];
            for (var i = 0; i < gains.Length; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out gains[i]) ||
                    !float.IsFinite(gains[i]) ||
                    gains[i] < AudioEqualizer.MinimumGainDb ||
                    gains[i] > AudioEqualizer.MaximumGainDb)
                {
                    return new float[AudioEqualizer.BandCount];
                }
            }

            return gains;
        }
        set
        {
            if (value is null || value.Length != AudioEqualizer.BandCount)
            {
                throw new ArgumentException($"Exactly {AudioEqualizer.BandCount} equalizer gains are required.", nameof(value));
            }

            for (var i = 0; i < value.Length; i++)
            {
                if (!float.IsFinite(value[i]) ||
                    value[i] < AudioEqualizer.MinimumGainDb ||
                    value[i] > AudioEqualizer.MaximumGainDb)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "Equalizer gains must be finite values between -12 and 12 dB.");
                }
            }

            LocalMusicStore.Instance.SetSetting(
                LocalSettingKeys.EqualizerGains,
                string.Join(",", value.Select(gain => gain.ToString("R", CultureInfo.InvariantCulture))));
        }
    }

    public static bool FloatingLyricsOpen
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.FloatingLyricsOpen, false);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.FloatingLyricsOpen, value);
    }

    public static bool FloatingLyricsLocked
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.FloatingLyricsLocked, false);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.FloatingLyricsLocked, value);
    }

    public static bool FloatingLyricsCompactMode
    {
        get => LocalMusicStore.Instance.GetBoolSetting(LocalSettingKeys.FloatingLyricsCompactMode, false);
        set => LocalMusicStore.Instance.SetSetting(LocalSettingKeys.FloatingLyricsCompactMode, value);
    }

    public static double FloatingLyricsFontSize
    {
        get
        {
            var value = LocalMusicStore.Instance.GetStringSetting(
                LocalSettingKeys.FloatingLyricsFontSize,
                FloatingLyricsService.DefaultFontSize.ToString(CultureInfo.InvariantCulture));

            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? Math.Clamp(parsed, FloatingLyricsService.MinFontSize, FloatingLyricsService.MaxFontSize)
                : FloatingLyricsService.DefaultFontSize;
        }
        set
        {
            var normalized = Math.Clamp(value, FloatingLyricsService.MinFontSize, FloatingLyricsService.MaxFontSize);
            LocalMusicStore.Instance.SetSetting(LocalSettingKeys.FloatingLyricsFontSize, normalized.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>桌面歌词窗口上次的屏幕坐标（物理像素），未记录时为 null。</summary>
    public static int? FloatingLyricsWindowX
    {
        get => GetNullableIntSetting(LocalSettingKeys.FloatingLyricsWindowX);
        set => SetNullableIntSetting(LocalSettingKeys.FloatingLyricsWindowX, value);
    }

    public static int? FloatingLyricsWindowY
    {
        get => GetNullableIntSetting(LocalSettingKeys.FloatingLyricsWindowY);
        set => SetNullableIntSetting(LocalSettingKeys.FloatingLyricsWindowY, value);
    }

    /// <summary>桌面歌词窗口上次的宽度（逻辑像素），未记录时为 null。</summary>
    public static double? FloatingLyricsWindowWidth
    {
        get
        {
            var raw = LocalMusicStore.Instance.GetStringSetting(LocalSettingKeys.FloatingLyricsWindowWidth, string.Empty);
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
                ? parsed
                : null;
        }
        set => LocalMusicStore.Instance.SetSetting(
            LocalSettingKeys.FloatingLyricsWindowWidth,
            value is { } width && width > 0 ? width.ToString(CultureInfo.InvariantCulture) : string.Empty);
    }

    /// <summary>Android 悬浮歌词上次的位置（物理像素，相对屏幕左上角），未记录时为 null。</summary>
    public static int? FloatingLyricsOverlayX
    {
        get => GetNullableIntSetting(LocalSettingKeys.FloatingLyricsOverlayX);
        set => SetNullableIntSetting(LocalSettingKeys.FloatingLyricsOverlayX, value);
    }

    public static int? FloatingLyricsOverlayY
    {
        get => GetNullableIntSetting(LocalSettingKeys.FloatingLyricsOverlayY);
        set => SetNullableIntSetting(LocalSettingKeys.FloatingLyricsOverlayY, value);
    }

    /// <summary>是否已同意免责声明。</summary>
    public static bool DisclaimerAccepted
    {
        get => LocalMusicStore.Instance.DisclaimerAccepted;
        set => LocalMusicStore.Instance.SetDisclaimerAccepted(value);
    }

    private static int? GetNullableIntSetting(string key)
    {
        var raw = LocalMusicStore.Instance.GetStringSetting(key, string.Empty);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
    }

    private static void SetNullableIntSetting(string key, int? value)
    {
        LocalMusicStore.Instance.SetSetting(
            key,
            value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
    }

    public static string DefaultPlaybackQualityValue => DefaultPlaybackQuality switch
    {
        "标准 128k" => "128",
        "高品 320k" => "320",
        "无损 FLAC" => "flac",
        "高解析 High" => "high",
        _ => "flac"
    };

    public static void ClearSession()
    {
        LocalMusicStore.Instance.ClearCookies();
        LocalMusicStore.Instance.ClearUserProfileCache();
        ReplaceClient();
    }

    public static void ClearAllData()
    {
        LocalMusicStore.Instance.ClearAllData();
        ReplaceClient();
        PlayerService.Instance.ClearQueue();
    }

    private static void ReplaceClient()
    {
        if (_client is not null)
        {
            AuthSessionService.Instance.Detach(_client);
            _client.Dispose();
        }

        _client = CreateClient(loadSavedCookies: false);
    }

    /// <summary>
    /// 接口返回错误（HTTP 非 2xx、status=0、error_code≠0）时抛出异常，避免把失败当成功或当成空数据。
    /// </summary>
    public static void EnsureResponseSuccess(KugouResponse response, string action)
    {
        if (TryGetResponseError(response, out var errorMessage, out _, out _))
        {
            throw new InvalidOperationException($"{action}：{errorMessage}");
        }
    }


    private static long ParseLongOrZero(string? value)
    {
        return long.TryParse(value, out var parsed) ? parsed : 0;
    }

    private static async Task<KugouSong?> FindSongInPlaylistAsync(int listId, KugouSong target, CancellationToken cancellationToken)
    {
        const int pageSize = 100;
        for (var page = 1; page <= 20; page++)
        {
            var result = await Client.GetPlaylistTracksNewTypedAsync(listId.ToString(), page, pageSize, cancellationToken).ConfigureAwait(false);
            if (page == 1)
            {
                EnsureResponseSuccess(result.Raw, "获取我喜欢歌曲失败");
            }

            var match = result.Items.FirstOrDefault(song => IsSameSong(song, target));
            if (match is not null)
            {
                return match;
            }

            if (result.Items.Count == 0 || result.Total > 0 && page * pageSize >= result.Total)
            {
                break;
            }
        }

        return null;
    }

    private static bool IsFavoritePlaylist(KugouPlaylist playlist)
    {
        return playlist.IsDefault == true ||
            playlist.Name.Contains("我喜欢", StringComparison.OrdinalIgnoreCase) ||
            playlist.Name.Contains("喜欢", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryParsePlaylistId(KugouResponse response, out int listId)
    {
        listId = 0;
        using var doc = response.TryParseJson();
        if (doc is null) return false;

        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return false;

        if (TryExtractListId(root, out listId)) return true;

        if (root.TryGetProperty("data", out var data))
        {
            if (data.ValueKind == JsonValueKind.Object)
            {
                if (TryExtractListId(data, out listId)) return true;
                if (data.TryGetProperty("info", out var dataInfo) && dataInfo.ValueKind == JsonValueKind.Object && TryExtractListId(dataInfo, out listId))
                    return true;
                if (data.TryGetProperty("list", out var listNode) && listNode.ValueKind == JsonValueKind.Array && listNode.GetArrayLength() > 0)
                {
                    var first = listNode[0];
                    if (first.ValueKind == JsonValueKind.Object && TryExtractListId(first, out listId))
                        return true;
                }
            }
            if (data.ValueKind == JsonValueKind.Number && data.TryGetInt32(out listId) && listId > 0)
                return true;
            if (data.ValueKind == JsonValueKind.String && int.TryParse(data.GetString(), out listId) && listId > 0)
                return true;
        }

        if (root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object && TryExtractListId(info, out listId))
            return true;

        return false;
    }

    private static bool TryExtractListId(JsonElement element, out int listId)
    {
        listId = 0;
        if (element.TryGetProperty("listid", out var p1))
        {
            if (p1.ValueKind == JsonValueKind.Number && p1.TryGetInt32(out listId) && listId > 0) return true;
            if (p1.ValueKind == JsonValueKind.String && int.TryParse(p1.GetString(), out listId) && listId > 0) return true;
        }
        if (element.TryGetProperty("list_id", out var p2))
        {
            if (p2.ValueKind == JsonValueKind.Number && p2.TryGetInt32(out listId) && listId > 0) return true;
            if (p2.ValueKind == JsonValueKind.String && int.TryParse(p2.GetString(), out listId) && listId > 0) return true;
        }
        if (element.TryGetProperty("global_collection_id", out var p3))
        {
            if (p3.ValueKind == JsonValueKind.Number && p3.TryGetInt32(out listId) && listId > 0) return true;
            if (p3.ValueKind == JsonValueKind.String && int.TryParse(p3.GetString(), out listId) && listId > 0) return true;
        }
        if (element.TryGetProperty("id", out var p4))
        {
            if (p4.ValueKind == JsonValueKind.Number && p4.TryGetInt32(out listId) && listId > 0) return true;
            if (p4.ValueKind == JsonValueKind.String && int.TryParse(p4.GetString(), out listId) && listId > 0) return true;
        }
        return false;
    }

    private static int ResolvePlaylistListId(KugouPlaylist? playlist)
    {
        return playlist?.Listid ?? playlist?.OriginalId ?? playlist?.Id ?? 0;
    }

    private static bool IsSameSong(KugouSong left, KugouSong right)
    {
        if (!string.IsNullOrWhiteSpace(left.Hash) && !string.IsNullOrWhiteSpace(right.Hash) && string.Equals(left.Hash, right.Hash, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (left.MixSongId > 0 && right.MixSongId > 0 && left.MixSongId == right.MixSongId)
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(left.Id) && string.Equals(left.Id, right.Id, StringComparison.Ordinal);
    }

    private static KugouLiteClient CreateClient(bool loadSavedCookies = true)
    {
        var client = new KugouLiteClient();
        AuthSessionService.Instance.Attach(client);
        if (!loadSavedCookies)
        {
            return client;
        }

        foreach (var cookie in LocalMusicStore.Instance.LoadCookies())
        {
            client.CookieStore.Set(cookie.Key, cookie.Value);
        }

        return client;
    }
}
