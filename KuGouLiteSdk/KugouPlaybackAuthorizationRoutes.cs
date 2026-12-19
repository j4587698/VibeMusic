using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesPlaybackAuthorizationRoute(string route) => route.ToLowerInvariant() is
        "/song/auth" or "/song/url/auth" or "/song/url/auth/merge" or "/user/verify";

    private async Task<KugouResponse> InvokePlaybackAuthorizationRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var normalizedRoute = route.ToLowerInvariant();
        if (normalizedRoute == "/song/url/auth/merge")
        {
            var authorization = await InvokePlaybackAuthorizationRouteAsync("/song/auth", values, cancellationToken).ConfigureAwait(false);
            authorization.EnsureSuccessStatusCode();
            using var json = authorization.TryParseJson();
            if (json is null || !json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Playback authorization response is missing data.");
            var auth = TryReadString(data, "auth");
            var openTime = TryReadString(data, "open_time");
            if (string.IsNullOrEmpty(auth) && string.IsNullOrEmpty(openTime))
                throw new InvalidDataException("Playback authorization response is missing auth and open_time.");
            var next = new Dictionary<string, object?>(values, StringComparer.Ordinal)
            {
                ["auth"] = auth ?? string.Empty,
                ["open_time"] = openTime ?? "0"
            };
            return await InvokePlaybackAuthorizationRouteAsync("/song/url/auth", next, cancellationToken).ConfigureAwait(false);
        }

        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get(route).Upstream,
            Method = HttpMethod.Get
        };
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        if (!request.Cookies.ContainsKey("dfid") && string.IsNullOrWhiteSpace(CookieStore.Get("dfid")))
            request.Cookies["dfid"] = KugouCrypto.RandomString(24);
        var hash = (ReadTextValue(values, "hash") ?? string.Empty).ToLowerInvariant();
        var authValue = ReadTextValue(values, "auth") ??
            (request.Cookies.TryGetValue("auth", out var cookieAuth) ? cookieAuth : CookieStore.Get("auth")) ?? string.Empty;
        if (normalizedRoute == "/user/verify")
        {
            request.Params["module_id"] = 51;
            request.Headers["x-router"] = "trackercdngz.kugou.com";
        }
        else if (normalizedRoute == "/song/auth")
        {
            request.Params["authorization"] = authValue;
            request.Params["module_id"] = 51;
            request.Params["album_audio_id"] = ReadLongValue(values, "album_audio_id", 0);
            request.Params["clientver"] = 11561;
            request.Params["hash"] = hash;
            request.Headers["x-router"] = "trackercdngz.kugou.com";
        }
        else
        {
            var quality = ReadTextValue(values, "quality") ?? "128";
            if (quality is "piano" or "acappella" or "subwoofer" or "ancient" or "dj" or "surnay")
                quality = "magic_" + quality;
            Copy(D(("album_id", ReadLongValue(values, "album_id", 0)), ("area_code", 1), ("module", ""),
                ("hash", hash), ("need_m", 0), ("ssa_flag", "is_fromtrack"), ("version", 11430),
                ("open_time", ReadTextValue(values, "open_time") ?? "0"), ("ptype", 0), ("need_ogg", 1),
                ("page_id", 967177915), ("auth", authValue), ("mtype", 0), ("quality", quality),
                ("album_audio_id", ReadLongValue(values, "album_audio_id", 0)), ("behavior", "play"), ("pid", 411),
                ("module_id", 51), ("cmd", 26), ("ppage_id", ReadTextValue(values, "ppage_id") ?? "356753938,823673182,967485191"),
                ("clientver", 11561), ("pidversion", 3001), ("cdnBackup", 1)), request.Params);
            request.EncryptKey = true;
        }
        var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (normalizedRoute == "/user/verify")
        {
            using var json = response.TryParseJson();
            if (json is not null && json.RootElement.TryGetProperty("status", out var status) &&
                status.ValueKind == JsonValueKind.Number && status.GetInt32() == 1 &&
                json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            {
                var auth = TryReadString(data, "auth");
                if (!string.IsNullOrEmpty(auth)) CookieStore.Set("auth", auth);
            }
        }
        return response;
    }
}
