using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesListenTogetherRoute(string route) => route.ToLowerInvariant() is
        "/listen/together/chat" or "/listen/together/discovery" or "/listen/together/music" or "/listen/together/room" or "/listen/together/study";

    private Task<KugouResponse> InvokeListenTogetherRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var input = new Dictionary<string, object?>(values, StringComparer.Ordinal);
        if (input.TryGetValue("body", out var bodyValue) && bodyValue is not null)
        {
            try
            {
                using var bodyJson = JsonDocument.Parse(bodyValue is string text ? text : KugouCrypto.ToJson(bodyValue));
                if (bodyJson.RootElement.ValueKind == JsonValueKind.Object)
                    foreach (var property in bodyJson.RootElement.EnumerateObject())
                        input[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.Clone();
            }
            catch (JsonException) { }
        }
        string Text(string name, string fallback = "")
        {
            var value = ReadTextValue(input, name);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        int Number(string name, int fallback = 0)
        {
            var value = ReadIntValue(input, name, fallback);
            return value == 0 ? fallback : value;
        }
        object Value(string name, object fallback)
            => input.TryGetValue(name, out var value) && value is not null &&
               (value is not JsonElement element || element.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                ? value : fallback;
        static object JsonValue(JsonElement element, string name, string alternate)
        {
            if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
                if (!element.TryGetProperty(alternate, out value) || value.ValueKind == JsonValueKind.Null) return "";
            return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.Clone();
        }
        JsonElement? ParseJson(string name, JsonValueKind kind)
        {
            if (!input.TryGetValue(name, out var value) || value is null) return null;
            try
            {
                using var parsed = JsonDocument.Parse(value is string text ? text : KugouCrypto.ToJson(value));
                return parsed.RootElement.ValueKind == kind ? parsed.RootElement.Clone() : null;
            }
            catch (JsonException) { return null; }
        }
        object[] AudioList()
        {
            var list = ParseJson("audios", JsonValueKind.Array);
            if (list is null) return [];
            var result = new List<object>();
            foreach (var audio in list.Value.EnumerateArray().Take(50))
            {
                if (audio.ValueKind != JsonValueKind.Object) continue;
                var hash = TryReadString(audio, "hash");
                if (string.IsNullOrEmpty(hash)) continue;
                var mix = JsonValue(audio, "mixsongid", "mixSongId");
                result.Add(D(("hash", hash), ("mixsongid", mix), ("fid", TryReadInt32(audio, "fid") ?? 0)));
            }
            return result.ToArray();
        }
        var op = Text("operation");
        var roomId = Text("roomid", Text("room_id"));
        var groupId = Text("groupid", Text("room_id"));
        var biz = Text("biz", "1000");
        var token = Text("token", Text("cookie:token", CookieStore.Get("token") ?? ""));
        var user = long.TryParse(Text("userid", Text("cookie:userid", CookieStore.Get("userid") ?? "0")), out var parsedUser) ? parsedUser : 0;
        var auth = D(("userid", user), ("token", token));
        var query = D();
        object? body = null;
        var method = HttpMethod.Get;
        var host = "https://youth.kugou.com";
        string path;
        var domain = route.ToLowerInvariant();
        if (domain == "/listen/together/chat")
        {
            host = "https://gateway.kugou.com";
            method = HttpMethod.Post;
            body = auth;
            auth["biz"] = biz;
            auth["groupid"] = groupId;
            if (op == "send")
            {
                path = "/rmservice/v1/group/chat";
                auth["message"] = D(("msgtype", Number("msgtype", 801)), ("nickname", Text("nickname")),
                    ("img", Text("img")), ("alert", Text("alert", Text("message"))));
            }
            else if (op == "history")
            {
                path = "/rmservice/v1/group/msg_history";
                auth["maxid"] = Text("maxid", "0");
                auth["pagesize"] = Text("pagesize", "20");
            }
            else throw new ArgumentException("Unsupported chat operation.", nameof(values));
        }
        else if (domain == "/listen/together/discovery")
        {
            path = op switch
            {
                "channel_search" => "/v1/search/channel",
                "kugroup_square" => "/v1/kugroup/square",
                "genting_square" => "/v1/genting/square",
                "kugroup_streamers" => "/v1/kugroup/get_streamer_list",
                "genting_streamers" => "/v1/genting/get_streamer_list",
                "recent_rooms" => "/v3/user/recent_room_dynamic",
                "privilege" => "/v1/privilege/operate",
                "genting_recommend" => "/v1/genting/recommend",
                _ => throw new ArgumentException("Unsupported discovery operation.", nameof(values))
            };
            if (op == "channel_search") { query["keyword"] = Text("keyword"); query["page"] = Number("page", 1); query["position"] = Number("position", 1); }
            if (op is "kugroup_square" or "genting_square" or "genting_streamers" or "genting_recommend")
            {
                query["page"] = Number("page", 1); query["pagesize"] = Number("pagesize", 20);
                if (op is "kugroup_square" or "genting_square") query["order_type"] = Number("order_type", 1);
            }
            if (op == "kugroup_streamers") { query["longitude"] = Text("longitude", "0"); query["latitude"] = Text("latitude", "0"); }
            if (op == "privilege") query["event_type"] = Number("event_type", 4);
            if (op == "genting_recommend") { host = "https://concepts.kugou.com"; method = HttpMethod.Post; query["room_biz"] = Number("room_biz", 1006); body = D(); }
        }
        else if (domain == "/listen/together/room")
        {
            host = op == "check_minor" ? "https://youth.kugou.com" : "https://gateway.kugou.com";
            path = op switch
            {
                "create" => "/rmservice/v1/group/create", "join" => "/rmservice/v1/group/join",
                "state" => "/rmservice/v1/group/info", "heartbeat" => "/rmservice/v1/group/heartbeat",
                "status" => "/rmservice/v1/user/get_status", "leave" => "/rmservice/v1/group/leave",
                "dismiss" => "/rmservice/v1/group/dismiss", "update_chat" => "/rmservice/v1/group/update_info",
                "check_minor" => "/v1/risk/check_minor",
                _ => throw new ArgumentException("Unsupported room operation.", nameof(values))
            };
            if (op != "check_minor") { method = HttpMethod.Post; body = auth; auth["biz"] = biz; auth["groupid"] = groupId; }
            if (op == "state") { query["biz"] = biz; body = D(("groupid", groupId)); }
            if (op == "update_chat") body = D(("groupid", groupId), ("biz", "1009"), ("switch", D(("chat", Number("chat") == 1 ? 1 : 2))));
            if (op == "join") auth["pass_through_data"] = ParseJson("pass_through_data", JsonValueKind.Object) ?? (object)D(("cp_notice", 1));
            if (op == "create")
            {
                auth.Remove("groupid");
                var privacy = ReadIntValue(input, "room_privacy", biz == "1009" ? 1 : 3);
                var extra = new Dictionary<string, object?>(StringComparer.Ordinal);
                if (ParseJson("pass_through_data", JsonValueKind.Object) is { } element)
                    foreach (var property in element.EnumerateObject()) extra[property.Name] = property.Value.Clone();
                extra["room_privacy"] = privacy;
                extra["cp_notice"] = 1;
                auth["pass_through_data"] = extra;
                if (biz == "1009")
                {
                    auth["introduction"] = Text("introduction", Text("room_name"));
                    extra["room_bg_content"] = KugouCrypto.ToJson(D(("bg_img", Text("background_url", "https://youthimgbssdl.kugou.com/6e9cdcef8d163d06225d8cbeaa2f1ece.JPEG")),
                        ("room_bg_type", Text("room_bg_type", "2"))));
                    if (privacy == 1) extra["global_collection_id"] = Text("global_collection_id");
                    else auth["capacity"] = Number("capacity", 5);
                }
                else
                {
                    var defined = ParseJson("biz_defined_data", JsonValueKind.Array);
                    auth["biz_defined_data"] = defined is { } entries && entries.GetArrayLength() > 0
                        ? entries : new[] { D(("key", "lyric_switch"), ("value", 1)) };
                }
            }
        }
        else if (domain == "/listen/together/study")
        {
            path = op switch
            {
                "created_rooms" => "/v1/study/user_create_room_list", "delete_created_room" => "/youth/v1/room/delete_room",
                "list" => "/v1/room/get_room_list_by_tag", "detail" => "/v1/room/get_room_detail",
                "members" => "/v1/room/get_member_list", "configure" => "/v1/user/make_room",
                "sync_player" => "/v1/music/sync_player", "playlist" => "/v1/music/fetch_list",
                _ => throw new ArgumentException("Unsupported study operation.", nameof(values))
            };
            if (op == "delete_created_room")
            {
                host = "https://gateway.kugou.com"; method = HttpMethod.Delete;
                query["global_collection_id"] = Text("global_collection_id", Text("channel_id")); query["roomid"] = roomId;
            }
            if (op == "list")
                Copy(D(("page", Number("page", 1)), ("pagesize", Number("pagesize", 20)), ("sort", Number("sort")),
                    ("page_id", Number("page_id", 191708212)), ("ppage_id", Text("ppage_id", "356753938")), ("tag_id", Text("tag_id"))), query);
            if (op is "detail" or "members") query["room_id"] = Text("room_id");
            if (op == "members") { query["page"] = Number("page", 1); query["pagesize"] = Number("pagesize", 20); query["member_type"] = ReadIntValue(input, "member_type", 1); }
            if (op is "configure" or "sync_player" or "playlist")
            {
                method = HttpMethod.Post;
                var musicType = Number("music_type", 1);
                query["page_id"] = Number("page_id", op == "configure" ? musicType switch { 2 => 971343961, 3 => 711357575, _ => 711586122 } : 711586122);
                query["ppage_id"] = Text("ppage_id", "356753938");
                if (op == "configure")
                {
                    query["type"] = ReadIntValue(input, "type", 1);
                    var config = D(("room_id", Text("room_id")), ("room_name", Text("room_name")), ("global_collection_id", Text("global_collection_id")),
                        ("room_notice", Text("room_notice")), ("allow_chat", ReadIntValue(input, "allow_chat", 1)), ("room_tag", Text("room_tag", "2")), ("music_type", musicType));
                    if (musicType is 1 or 2) { if (Text("music_style") is { Length: > 0 } style) config["music_style"] = style; if (ParseJson("audios", JsonValueKind.Array) is { } audios && audios.GetArrayLength() > 0) config["audios"] = audios; }
                    else if (musicType == 3) config["white_noise_type"] = Number("white_noise_type", 1);
                    body = config;
                }
                else { auth["roomid"] = roomId; auth["frm"] = Number("frm", 2); if (op == "playlist") auth["pagesize"] = Number("pagesize", 50); body = auth; }
            }
        }
        else
        {
            host = "https://gateway.kugou.com";
            path = op switch
            {
                "history" => "/youth/v1/genting/history", "list" => "/youth/v2/genting/recommend",
                "detail" => "/youth/v1/genting/get_musicroom_info", "members" => "/youth/v1/genting/get_musicroom_member",
                "initialize" => "/youth/v1/genting/init_musicroom", "sync_player" => "/youth/v1/genting/music_sync_player",
                "playback_url" => "/youth/v1/genting/music_reqcmd", "switch_song" => "/youth/v1/genting/music_sw",
                "player_operation" => "/youth/v1/genting/music_player_opr", "playlist" => "/youth/v1/genting/music_fetch_list",
                "recent_playlist" => "/youth/v1/genting/music_recent_list", "order_song" => "/youth/v1/genting/order_song",
                "song_order_list" => "/youth/v1/genting/song_order_list", "remove_song" => "/youth/v1/genting/remove_song",
                "music_add" => "/youth/v1/genting/music_add",
                _ => throw new ArgumentException("Unsupported music room operation.", nameof(values))
            };
            if (op == "history") query["last_id"] = Number("last_id");
            else if (op == "list")
            {
                method = HttpMethod.Post; body = D(("data", ParseJson("behaviors", JsonValueKind.Array) ?? (object)Array.Empty<object>()));
                Copy(D(("page", Math.Max(0, Number("page", 1) - 1)), ("pagesize", Number("pagesize", 20)), ("loop_pick", Number("loop_pick")),
                    ("tags", Text("tags")), ("room_biz", "1009")), query);
                if (Text("mixsongid") is { Length: > 0 } mix) query["mixsongid"] = mix;
            }
            else if (op == "playback_url")
            {
                method = HttpMethod.Post; query["page_id"] = 147780134; query["ppage_id"] = "356753938";
                auth["roomid"] = roomId; auth["audio"] = D(("hash", Text("hash")), ("mixsongid", Value("mixsongid", ""))); body = auth;
            }
            else
            {
                query["roomid"] = roomId;
                if (op == "detail") query["biz"] = Text("biz", "1009");
                else if (op == "members") { query["page"] = Math.Max(1, Number("page", 1)); query["pagesize"] = Number("pagesize", 100); query["apiver"] = "3"; }
                else if (op != "song_order_list")
                {
                    method = HttpMethod.Post;
                    if (op == "sync_player") { query["frm"] = Number("frm", 2); body = D(); }
                    if (op == "recent_playlist") body = "";
                    if (op == "order_song") body = D(("mixsongid", Value("mixsongid", "")), ("hash", Text("hash")));
                    if (op == "remove_song") body = D(("mixsongid", Value("mixsongid", "")), ("hash", Text("hash")), ("order_userid", Text("order_userid")));
                    if (op == "switch_song") body = D(("act_type", Number("act_type", 1)), ("list_version", Text("list_version")),
                        ("is_auto", Number("is_auto") != 0 ? "1" : "0"), ("audio", D(("hash", Text("hash")), ("mixsongid", Value("mixsongid", "")))));
                    if (op == "player_operation")
                    {
                        var action = Number("action", 3); var player = D(("action", action));
                        if (action == 1) player["play_mode"] = Number("play_mode", 1);
                        if (action == 2) player["progress"] = Math.Max(0, Number("progress"));
                        if (action == 3) player["pause"] = Number("pause", 2) == 1 ? "1" : "2";
                        body = player;
                    }
                    if (op == "playlist")
                    {
                        var playlist = D(("pagesize", Number("pagesize", 50)));
                        if (ParseJson("audio", JsonValueKind.Object) is { } audio && TryReadString(audio, "hash") is { Length: > 0 } hash)
                            playlist["audio"] = D(("hash", hash), ("mixsongid", JsonValue(audio, "mixsongid", "mixSongId")));
                        body = playlist;
                    }
                    if (op is "initialize" or "music_add")
                    {
                        var playback = D(("sendall", ReadIntValue(input, "sendall", 1)), ("audios", AudioList()));
                        if (ParseJson("progress_info", JsonValueKind.Object) is { } progress) playback["progress_info"] = progress;
                        if (op == "music_add")
                        {
                            playback["action"] = Number("action", 4); playback["list_version"] = Text("list_version");
                            if (Text("order_userid") is { Length: > 0 } orderUser) { query["order_userid"] = orderUser; query["source"] = Text("source", "1"); }
                        }
                        body = playback;
                    }
                }
            }
        }
        var request = new KugouRequest { BaseUri = new Uri(host), Path = path, Method = method, Body = body };
        Copy(query, request.Params);
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return SendAsync(request, cancellationToken);
    }
}
