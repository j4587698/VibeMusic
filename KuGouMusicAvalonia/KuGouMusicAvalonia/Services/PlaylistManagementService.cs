using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using KuGou.Lite;

namespace KuGouMusicAvalonia.Services;

internal sealed record EditablePlaylist(KugouPlaylist Playlist, long TotalVersion, string UserId);

internal static class PlaylistManagementService
{
    public static async Task<EditablePlaylist?> FindEditableAsync(KugouPlaylist target)
    {
        if (!MusicService.IsLoggedIn) return null;
        var userId = MusicService.Client.CookieStore.Get("userid")!;
        if (target.Type == 1 || target.ListCreateUserid is { } creator && creator.ToString() != userId)
            return null;
        const int pageSize = 100;
        for (var page = 1; page <= 100; page++)
        {
            var result = await MusicService.Client.GetUserPlaylistsTypedAsync(page, pageSize);
            MusicService.EnsureResponseSuccess(result.Raw, "验证歌单归属失败");
            if (userId != MusicService.Client.CookieStore.Get("userid"))
                throw new InvalidOperationException("账号已切换，请重新打开歌单");

            var owned = result.Items.FirstOrDefault(candidate =>
                candidate.Type == 0 && candidate.Listid is > 0 &&
                (candidate.ListCreateUserid is null || candidate.ListCreateUserid.Value.ToString() == userId) &&
                ((!string.IsNullOrWhiteSpace(target.GlobalCollectionId) &&
                  candidate.GlobalCollectionId == target.GlobalCollectionId) ||
                 (target.ListCreateUserid?.ToString() == userId && target.Listid == candidate.Listid)));
            if (owned is not null)
            {
                using var json = result.Raw.TryParseJson();
                return new EditablePlaylist(owned, ReadVersion(json?.RootElement, "total_ver"), userId);
            }
            if (result.Items.Count < pageSize || result.Total > 0 && page * pageSize >= result.Total)
                return null;
        }
        throw new InvalidOperationException("歌单数量超过归属检查上限，无法安全启用编辑");
    }

    public static void EnsureCurrentAccount(EditablePlaylist context)
    {
        if (!MusicService.IsLoggedIn || MusicService.Client.CookieStore.Get("userid") != context.UserId)
            throw new InvalidOperationException("登录账号已变化，请重新打开歌单");
    }

    public static async Task UpdateAsync(EditablePlaylist context, string name, string intro)
    {
        EnsureCurrentAccount(context);
        var playlist = context.Playlist;
        var response = await MusicService.Client.InvokeRouteAsync("/playlist/update", new Dictionary<string, object?>
        {
            ["listid"] = playlist.Listid,
            ["total_ver"] = context.TotalVersion,
            ["type"] = playlist.Type,
            ["sort"] = playlist.Sort,
            ["tags"] = playlist.Tags,
            ["name"] = name,
            ["intro"] = intro
        });
        MusicService.EnsureResponseSuccess(response, "保存歌单失败");
    }

    public static long ReadVersion(JsonElement? root, string name)
    {
        if (root is not { ValueKind: JsonValueKind.Object } element) return 0;
        if (element.TryGetProperty(name, out var value) && long.TryParse(value.ToString(), out var version))
            return version;
        return element.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            ? ReadVersion(data, name)
            : 0;
    }
}
