namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesArtistFollowRoute(string route) =>
        route.Equals("/artist/follow", StringComparison.OrdinalIgnoreCase) ||
        route.Equals("/artist/unfollow", StringComparison.OrdinalIgnoreCase);

    private Task<KugouResponse> InvokeArtistFollowRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var singerId = ReadLongValue(values, "id", 0);
        if (singerId <= 0)
            throw new ArgumentException("A positive artist ID is required.", nameof(values));

        string? Value(string name) => ReadTextValue(values, name);
        string? Cookie(string name) => Value("cookie:" + name) ?? CookieStore.Get(name);
        var userId = long.TryParse(Value("userid") ?? Cookie("userid"), out var parsedUserId) ? parsedUserId : 0;
        var token = Value("token") ?? Cookie("token") ?? string.Empty;
        if (userId <= 0 || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("A logged-in KuGou account is required to follow an artist.");

        var clientTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var encrypted = KugouCrypto.AesEncryptHex(D(("singerid", singerId), ("token", token)));
        var body = D(
            ("plat", 0),
            ("userid", userId),
            ("singerid", singerId),
            ("source", 7),
            ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("clienttime", clientTime), ("key", encrypted.Key)))),
            ("params", encrypted.CipherHex));

        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get(route).Upstream,
            Method = HttpMethod.Post,
            Body = body
        };
        if (route.Equals("/artist/follow", StringComparison.OrdinalIgnoreCase))
            request.Params["clienttime"] = clientTime;

        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);

        return SendAsync(request, cancellationToken);
    }
}
