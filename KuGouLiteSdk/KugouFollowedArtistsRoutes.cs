namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private Task<KugouResponse> InvokeFollowedArtistsRouteAsync(
        Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string? Value(string name) => ReadTextValue(values, name);
        string? Cookie(string name) => Value("cookie:" + name) ?? CookieStore.Get(name);
        var userId = long.TryParse(Value("userid") ?? Cookie("userid"), out var parsedUserId) ? parsedUserId : 0;
        var token = Value("token") ?? Cookie("token") ?? string.Empty;
        if (userId <= 0 || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("A logged-in KuGou account is required to list followed artists.");

        var clientTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get("/user/follow").Upstream,
            Method = HttpMethod.Post,
            Body = D(
                ("merge", 2),
                ("need_iden_type", 1),
                ("ext_params", "k_pic,jumptype,singerid,score"),
                ("userid", userId),
                ("type", 0),
                ("id_type", 0),
                ("p", KugouCrypto.RsaRawEncryptHex(D(("clienttime", clientTime), ("token", token))).ToUpperInvariant())
            )
        };
        request.Params["plat"] = 1;
        request.Headers["x-router"] = "relationuser.kugou.com";

        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);

        return SendAsync(request, cancellationToken);
    }
}
