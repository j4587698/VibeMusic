namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesTeamRoute(string route) => route.ToLowerInvariant() is
        "/team/history" or "/team/join" or "/team/my" or "/team/my/info" or "/team/my/status" or "/team/period/info";

    private Task<KugouResponse> InvokeTeamRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var normalizedRoute = route.ToLowerInvariant();
        string? Value(string key) => ReadTextValue(values, key);
        string? Cookie(string key) => Value("cookie:" + key) ?? CookieStore.Get(key);
        var token = Value("token") ?? Cookie("token") ?? string.Empty;
        var userId = long.TryParse(Value("userid") ?? Cookie("userid"), out var parsed) ? parsed : 0;
        var mid = Cookie("KUGOU_API_MID") ?? Value("mid") ?? string.Empty;
        var dfid = Value("dfid") ?? Cookie("dfid") ?? "-";
        var uuid = Value("uuid") ?? Cookie("uuid") ?? "-";
        var encryptedToken = "h5" + KugouCrypto.RsaRawEncryptHex("moc.uoguk.59::" + token).ToUpperInvariant();
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get(route).Upstream,
            Method = normalizedRoute is "/team/join" or "/team/my" ? HttpMethod.Post : HttpMethod.Get,
            ClearDefaultParams = true,
            NotSignature = true
        };
        Copy(D(("srcappid", KugouConstants.SourceAppId), ("clientver", KugouConstants.LiteClientVersion),
            ("clienttime", now), ("mid", mid), ("uuid", uuid), ("dfid", dfid),
            ("appid", KugouConstants.LiteAppId), ("userid", userId), ("token", encryptedToken)), request.Params);
        if (normalizedRoute == "/team/history")
        {
            request.Params["page"] = ReadIntValue(values, "page", 1);
            request.Params["page_size"] = ReadIntValue(values, "page_size", 10);
        }
        else if (normalizedRoute is "/team/my/info" or "/team/my/status")
        {
            var periodId = Value("period_id");
            if (periodId is not null) request.Params["period_id"] = periodId;
        }
        else if (request.Method == HttpMethod.Post)
        {
            var name = normalizedRoute == "/team/join" ? "team_code" : "period_id";
            var value = Value(name);
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException($"{name} is required.", nameof(values));
            request.Body = D((name, value));
        }
        var signaturePayload = string.Concat(request.Params
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => $"{item.Key}={KugouCrypto.FormatValueForQuery(item.Value)}"));
        var body = request.Body is null ? string.Empty : KugouCrypto.ToJson(request.Body);
        request.Params["signature"] = KugouCrypto.Md5Hex(
            $"{KugouConstants.WebSignatureSalt}{signaturePayload}{body}{KugouConstants.WebSignatureSalt}");
        request.Headers["Host"] = "gateway.kugou.com";
        foreach (var cookie in ExtractPrefixed(values, "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return SendAsync(request, cancellationToken);
    }
}
