using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private const string SongCommentCode = "fc4be23b4e972707f36b8a828a93ba8a";
    private const string AlbumCommentCode = "94f1792ced1df89aa68a7939eaf2efca";
    private const string PlaylistCommentCode = "ca53b96fe5a1d9c22d71c8f522ef7c4f";
    private const string SongBarrageCode = "articulossong";
    private const string VideoBarrageCode = "db3664c219a6e350b00ab08d7f723a79";

    private static bool UsesCommentMutationRoute(string route) => route.ToLowerInvariant() is
        "/comment/album/send" or "/comment/floor/send" or "/comment/music/del" or "/comment/music/send" or
        "/comment/playlist/send" or "/song/barrage" or "/song/barrage/send" or "/video/barrage" or "/video/barrage/send";

    private async Task<KugouResponse> InvokeCommentMutationRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var normalized = route.ToLowerInvariant();
        string? First(params string[] names)
        {
            foreach (var name in names)
            {
                var value = ReadTextValue(values, name);
                if (!string.IsNullOrEmpty(value)) return value;
            }
            return null;
        }
        string? Cookie(string key) => First("cookie:" + key) ?? CookieStore.Get(key);
        var video = normalized.StartsWith("/video/barrage", StringComparison.Ordinal);
        var barrage = video || normalized.StartsWith("/song/barrage", StringComparison.Ordinal);
        var listing = normalized is "/song/barrage" or "/video/barrage";
        var deleting = normalized == "/comment/music/del";
        var reply = normalized == "/comment/floor/send";
        var content = First("content");
        if (!listing && !deleting && string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Comment content is required.", nameof(values));
        var type = First("resource_type", "resourceType")?.ToLowerInvariant();
        var code = normalized switch
        {
            "/comment/album/send" => AlbumCommentCode,
            "/comment/playlist/send" => PlaylistCommentCode,
            "/song/barrage" or "/song/barrage/send" => SongBarrageCode,
            "/video/barrage" or "/video/barrage/send" => VideoBarrageCode,
            _ => First("code") ?? (type == "album" ? AlbumCommentCode : type == "playlist" ? PlaylistCommentCode : SongCommentCode)
        };
        var id = normalized switch
        {
            "/comment/album/send" => First("album_id", "special_id", "childrenid", "id"),
            "/comment/playlist/send" => First("playlist_id", "special_id", "childrenid", "id"),
            _ when video => First("video_id", "childrenid", "id"),
            _ => First("special_id", "childrenid", "id")
        };
        var hash = video ? First("hash", "mvhash", "extdata") : First("hash", "schash", "extdata");
        var mix = First("mixsongid", "album_audio_id");
        var name = First("name", "song_name", "album_name", "playlist_name", "video_name", "childrenname");
        var cid = First("cid", "comment_id");
        var tid = First("tid");
        if (deleting && cid is null) throw new ArgumentException("Comment ID is required.", nameof(values));
        if (reply && (id is null || tid is null)) throw new ArgumentException("Resource ID and thread ID are required.", nameof(values));
        if (barrage && id is null && hash is null) throw new ArgumentException("Resource ID or hash is required.", nameof(values));

        var clientTime = ReadLongValue(values, "clienttime", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var mid = First("mid") ?? Cookie("KUGOU_API_MID") ?? string.Empty;
        var token = First("clienttoken", "token") ?? Cookie("token") ?? string.Empty;
        var userId = First("kugouid", "userid") ?? Cookie("userid") ?? "0";
        var dfid = First("dfid") ?? Cookie("dfid") ?? "-";
        var uuid = First("uuid") ?? Cookie("uuid") ?? "-";
        var cookieValues = ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:");

        KugouRequest NewCommentRequest(string action, HttpMethod method)
        {
            var request = new KugouRequest
            {
                Path = "/index.php",
                Method = method,
                ClearDefaultParams = true,
                NotSignature = true
            };
            request.Headers["x-router"] = "m.comment.service.kugou.com";
            request.Params["r"] = action;
            request.Params["code"] = code;
            foreach (var cookie in cookieValues) request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
            return request;
        }
        void Add(KugouRequest request, string key, object? value)
        {
            if (value is not null && (value is not string text || text.Length > 0)) request.Params[key] = value;
        }
        void AddIdentity(KugouRequest request, string key)
        {
            Copy(D(("kugouid", userId), ("ver", First("ver") ?? "6"), ("clienttoken", token),
                ("appid", KugouConstants.LiteAppId), ("clientver", KugouConstants.LiteClientVersion),
                ("mid", mid), ("clienttime", clientTime), ("key", key), ("uuid", uuid), ("dfid", dfid)), request.Params);
            if (token.Length == 0) request.Params.Remove("clienttoken");
            if (mid.Length == 0) request.Params.Remove("mid");
        }
        KugouRequest BarrageList(int pageSize)
        {
            var request = NewCommentRequest("comments/getCommentWithLike", HttpMethod.Get);
            Add(request, "childrenid", id);
            if (id is null) Add(request, "extdata", hash);
            Add(request, "childrenname", name);
            if (!video) Add(request, "mixsongid", mix);
            request.Params["p"] = listing ? First("page", "p") ?? "1" : "1";
            request.Params["pagesize"] = listing ? First("pagesize") ?? "20" : pageSize;
            AddIdentity(request, KugouCrypto.SignParamsKey(clientTime));
            return request;
        }
        if (listing) return await SendAsync(BarrageList(1), cancellationToken).ConfigureAwait(false);

        var needLookup = barrage ? id is null
            : normalized is "/comment/music/send" ? (id is null || name is null) && mix is not null
            : deleting ? id is null && mix is not null
            : (normalized is "/comment/album/send" or "/comment/playlist/send" or "/comment/floor/send") && name is null;
        if (needLookup)
        {
            KugouRequest lookup;
            if (barrage) lookup = BarrageList(1);
            else
            {
                var service = normalized is "/comment/album/send" or "/comment/playlist/send" ||
                    reply && code is AlbumCommentCode or PlaylistCommentCode;
                lookup = new KugouRequest
                {
                    Path = reply ? (service ? "/m.comment.service/v1/hot_replylist" : "/mcomment/v1/hot_replylist")
                        : (service ? "/m.comment.service/v1/cmtlist" : "/mcomment/v1/cmtlist"),
                    Method = HttpMethod.Post
                };
                Copy(D(("need_show_image", 1), ("p", 1), ("pagesize", 1), ("show_classify", 1),
                    ("show_hotword_list", 1), ("code", code)), lookup.Params);
                Add(lookup, "childrenid", id);
                Add(lookup, "mixsongid", mix);
                Add(lookup, "tid", tid);
                if (!service && !reply) { lookup.Params["ver"] = 6; lookup.Params["extdata"] = "0"; }
                if (normalized == "/comment/playlist/send") { lookup.Params["content_type"] = 0; lookup.Params["tag"] = 5; }
                foreach (var cookie in cookieValues) lookup.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
            }
            var lookupResponse = await SendAsync(lookup, cancellationToken).ConfigureAwait(false);
            lookupResponse.EnsureSuccessStatusCode();
            using var json = lookupResponse.TryParseJson();
            if (json is null || json.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Unable to resolve comment resource.");
            var root = json.RootElement;
            id ??= TryReadString(root, "childrenid");
            if (root.TryGetProperty("list", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0)
            {
                var first = list[0];
                if (first.ValueKind == JsonValueKind.Object)
                {
                    id ??= TryReadString(first, "special_child_id");
                    name ??= TryReadString(first, "special_child_name") ?? TryReadString(first, "song_show_text");
                }
            }
        }
        if (string.IsNullOrEmpty(id)) throw new ArgumentException("Comment resource ID could not be resolved.", nameof(values));

        var action = deleting ? "commentsv2/delcomment" : reply ? "commentsv2/reply" : video ? "comments/addcomment" : "commentsv3/add";
        var result = NewCommentRequest(action, deleting || video ? HttpMethod.Get : HttpMethod.Post);
        Add(result, "childrenid", id);
        Add(result, "childrenname", name);
        if (video)
        {
            Copy(D(("ver", First("ver") ?? "1.02"), ("content", content), ("clientver", KugouConstants.LiteClientVersion),
                ("mid", mid), ("clienttoken", token), ("kugouid", userId), ("appid", KugouConstants.LiteAppId)), result.Params);
            if (mid.Length == 0) result.Params.Remove("mid");
            if (token.Length == 0) result.Params.Remove("clienttoken");
            Add(result, "pid", First("pid"));
        }
        else if (reply || deleting)
        {
            AddIdentity(result, KugouCrypto.SignParamsKey($"{clientTime}{mid}"));
            if (deleting) { Add(result, "cid", cid); Add(result, "tid", tid); }
            else
            {
                var pid = First("pid") ?? "0";
                var replyName = First("reply_user_name", "puser");
                var replyContent = First("reply_content", "pcontent");
                if (replyName is not null && replyContent is not null && !content!.Contains("//@", StringComparison.Ordinal))
                    content += $"//@{replyName}:{replyContent}";
                Add(result, "extdata", First("extdata"));
                result.Params["content"] = content;
                result.Params["tid"] = tid;
                result.Params["pid"] = pid;
                result.Params["is_t"] = First("is_t", "isT") ?? (pid == "0" ? "1" : "0");
                Add(result, "source", First("source"));
            }
        }
        else
        {
            var contentData = D(("content", content));
            if (mix is not null) contentData["album_audio_id"] = mix;
            if (First("title") is { } title) contentData["title"] = title;
            if (First("content_extdata") is { } extdata) contentData["extdata"] = extdata;
            contentData["images"] = values.TryGetValue("images", out var images) && images is not null && images is not string
                ? images : Array.Empty<object>();
            var body = KugouCrypto.ToJson(D(("data", contentData)));
            result.Body = body;
            result.Headers["Content-Type"] = "application/json; charset=UTF-8";
            AddIdentity(result, KugouCrypto.SignParamsKey($"{clientTime}{mid}{body}"));
            Add(result, "source", First("source"));
        }
        return await SendAsync(result, cancellationToken).ConfigureAwait(false);
    }
}
