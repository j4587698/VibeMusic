using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    public static string BuildPlaylistShareUrl(string id, bool isOwn, string? userId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return "https://activity.kugou.com/share/v-a00a45b0/index.html" +
            $"?u={Uri.EscapeDataString(userId ?? "0")}" +
            "&h1=143298444507010930495471534764048014549&h2=406dd14b2efd5e51affd6da64c84d0f6" +
            $"&specialid={(isOwn ? "-2147483648" : "0")}&global_specialid={Uri.EscapeDataString(id)}&cType={(isOwn ? "0" : "1")}";
    }

    private Task<KugouResponse> InvokeAlbumDynamicCoverAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var audioIds = (ReadTextValue(values, "album_audio_id") ?? "").Split(',');
        var albumIds = (ReadTextValue(values, "album_id") ?? "").Split(',');
        var data = new List<Dictionary<string, object?>>();
        for (var index = 0; index < audioIds.Length; index++)
        {
            var item = D(("album_audio_id", long.TryParse(audioIds[index], out var audioId) ? audioId : 0));
            if (index < albumIds.Length && long.TryParse(albumIds[index], out var albumId) && albumId > 0) item["album_id"] = albumId;
            data.Add(item);
        }
        var request = new KugouRequest
        {
            BaseUri = new Uri("https://kmrcdn.service.kugou.com"), Path = "/v2/album/audio",
            ClearDefaultParams = true, ClearDefaultHeaders = true, NotSignature = true
        };
        Copy(D(("appid", 1005), ("clientver", 20489), ("data", data), ("isCdn", 1),
            ("query", ReadTextValue(values, "query") is { Length: > 0 } query ? query : "audioPlay")), request.Params);
        const string salt = "OIlwieks28dk2k092lksi2UIkp";
        var payload = string.Concat(request.Params.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => $"{p.Key}={KugouCrypto.FormatValueForSignature(p.Value)}"));
        request.Params["signature"] = KugouCrypto.Md5Hex(salt + payload + salt);
        request.Headers["dfid"] = "-";
        request.Headers["mid"] = "undefined";
        request.Headers["clienttime"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        return SendAsync(request, cancellationToken);
    }

    private static bool UsesMiscellaneousRoute(string route) => route.ToLowerInvariant() is
        "/mv/collect" or "/mv/collect/del" or "/playlist/share/official" or "/user/visitors";

    private async Task<KugouResponse> InvokeMiscellaneousRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string? Value(string name) => ReadTextValue(values, name);
        string? Cookie(string name) => Value("cookie:" + name) ?? CookieStore.Get(name);
        var user = Value("userid") ?? Cookie("userid") ?? "0";
        var token = Value("token") ?? Cookie("token") ?? "";
        var mid = Value("mid") ?? Cookie("KUGOU_API_MID") ?? Cookie("mid") ?? "";
        var dfid = Value("dfid") ?? Cookie("dfid") ?? "-";
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var normalized = route.ToLowerInvariant();
        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get(route).Upstream,
            ClearDefaultParams = true
        };
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        if (normalized == "/playlist/share/official")
        {
            var id = Value("id");
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Playlist ID is required.", nameof(values));
            var own = ReadIntValue(values, "type", 1) == 1;
            var uid = Cookie("userid") ?? Value("userid") ?? "0";
            var link = BuildPlaylistShareUrl(id, own, uid);
            Copy(D(("caller", "mlist"), ("url", link), ("cmid", 5),
                ("md5", KugouCrypto.Md5Hex("kgclientshare" + KugouCrypto.Md5Hex(link)))), request.Params);
            request.NotSignature = true;
            request.ClearDefaultHeaders = true;
            request.Headers["User-Agent"] = "Android9-1070-10597-18-0-Share-wifi";
            request.Headers["KG-THash"] = RandomNumberGenerator.GetInt32(0x10000000).ToString("x7");
            return await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        request.Method = HttpMethod.Post;
        if (normalized == "/user/visitors")
        {
            var appId = ReadIntValue(values, "appid", KugouConstants.LiteAppId);
            var version = ReadIntValue(values, "clientver", appId == 3116 ? 10672 : 20809);
            var salt = appId == 3116 ? KugouConstants.AndroidSignatureSalt : "OIlwieks28dk2k092lksi2UIkp";
            var key = Value("rsaPublicKey") ?? (appId == 3116 ? KugouConstants.PublicLiteRsaKey : KugouConstants.PublicStandardRsaKey);
            var userId = long.TryParse(user, out var u) ? u : 0;
            var target = ReadLongValue(values, "t_userid", ReadLongValue(values, "visit_userid", userId));
            var encrypted = KugouCrypto.RsaRawEncryptHex(D(("clienttime", now), ("token", token), ("t_userid", target)), key).ToUpperInvariant();
            var body = D(("userid", userId), ("t_userid", target), ("p", encrypted), ("page", ReadIntValue(values, "page", 1)));
            if (Value("busi_type") is { Length: > 0 } busiType) body["busi_type"] = busiType;
            request.Body = body;
            Copy(D(("dfid", dfid), ("plat", "1"), ("clienttime", now.ToString()), ("mid", mid),
                ("uuid", Value("uuid") ?? "-"), ("clientver", version.ToString()), ("appid", appId.ToString())), request.Params);
            var payload = string.Concat(request.Params.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
            request.Params["signature"] = KugouCrypto.Md5Hex(salt + payload + KugouCrypto.ToJson(body) + salt);
            request.NotSignature = true;
            request.Headers["Content-Type"] = "text/plain; charset=ISO-8859-1";
            request.Headers["User-Agent"] = $"Android15-1070-{version}-201-0-User-wifi";
            request.Headers["KG-THash"] = "3980f3c";
            if (Value("kg_devid") is { Length: > 0 } device) request.Headers["KG-DEVID"] = device;
            if (Value("kg_clienttimems") is { Length: > 0 } milliseconds) request.Headers["KG-CLIENTTIMEMS"] = milliseconds;
            return await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        if (!long.TryParse(Value("id"), out var idValue) || idValue <= 0)
            throw new ArgumentException("A positive MV ID is required.", nameof(values));
        var aes = KugouCrypto.PlaylistAesEncrypt(D(("ctype", 2), ("data", new[] { D(("obj_id", idValue)) })));
        request.Body = Convert.FromBase64String(aes.CipherBase64);
        request.ClearDefaultParams = false;
        request.NotSignature = true;
        Copy(D(("clienttime", now), ("mid", Cookie("mid") ?? Value("mid") ?? "0"),
            ("key", KugouCrypto.SignParamsKey(now.ToString())), ("dfid", dfid),
            ("clientver", KugouConstants.LiteClientVersion), ("appid", KugouConstants.LiteAppId),
            ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("aes", aes.Key), ("uid", user), ("token", token))).ToUpperInvariant())), request.Params);
        request.Headers["User-Agent"] = $"Android9-1070-${{clientver}}-18-0-MV/{(normalized == "/mv/collect" ? "Care" : "UnCare")}-wifi";
        request.Headers["KG-THash"] = RandomNumberGenerator.GetInt32(0x10000000).ToString();
        request.Headers["Content-Type"] = "application/json";
        var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        using (var json = response.TryParseJson())
            if (json is not null) return response;
        try
        {
            var decoded = KugouCrypto.PlaylistAesDecrypt(Convert.ToBase64String(response.RawBody), aes.Key);
            using var json = JsonDocument.Parse(decoded);
            return response.WithBodyText(decoded);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or DecoderFallbackException)
        {
            throw new InvalidDataException("Unable to decode the MV collection response.", exception);
        }
    }
}
