namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesDiscoveryRoute(string route) => route.ToLowerInvariant() is
        "/ai/recommend/song" or "/home/discover" or "/longaudio/album/list" or "/longaudio/search" or "/longaudio/tag/list";

    private Task<KugouResponse> InvokeDiscoveryRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var normalized = route.ToLowerInvariant();
        var definition = KugouApiCatalog.Get(route);
        var request = new KugouRequest { Path = definition.Upstream, Method = normalized is "/ai/recommend/song" or "/home/discover" ? HttpMethod.Post : HttpMethod.Get };
        if (definition.Router is not null) request.Headers["x-router"] = definition.Router;
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        switch (normalized)
        {
            case "/ai/recommend/song":
                var source = ReadIntValue(values, "source", 2);
                var pageSize = ReadIntValue(values, "pagesize", 30);
                var page = ReadIntValue(values, "page", 1);
                request.Body = D(("apiver", 2), ("source", source == 0 ? 2 : source),
                    ("pagesize", pageSize == 0 ? 30 : pageSize), ("page", page == 0 ? 1 : page));
                break;
            case "/home/discover":
                var userId = ReadTextValue(values, "userid") ??
                    (request.Cookies.TryGetValue("userid", out var cookieUserId) ? cookieUserId : CookieStore.Get("userid")) ?? "0";
                var extra = values.TryGetValue("go_ky_extra", out var supplied) && supplied is not null
                    ? supplied : new[] { D(("key", "network"), ("val", "2")), D(("key", "play_mode"), ("val", "2")), D(("key", "no_mv_ret"), ("val", "1")) };
                request.Body = D(("support", ReadTextValue(values, "support") ?? "only_song"), ("userid", userId),
                    ("recall_type", ReadTextValue(values, "recall_type") ?? "song"),
                    ("today_play_num", ReadIntValue(values, "today_play_num", 0)), ("pagesize", ReadIntValue(values, "pagesize", 4)),
                    ("go_ky_extra", extra));
                Copy(D(("module_key", "home_discover_rec"), ("module_id", 1), ("area_code", 1),
                    ("platform", "android"), ("userid", userId), ("clientver", 20809)), request.Params);
                break;
            case "/longaudio/album/list":
                var tag = ReadIntValue(values, "tag_id", 906);
                var size = ReadIntValue(values, "page_size", 20);
                Copy(D(("api_ver", 2), ("gender", Math.Max(0, ReadIntValue(values, "gender", 0))),
                    ("sort", Math.Max(0, ReadIntValue(values, "sort", 0))),
                    ("tag_id", Math.Max(0, tag == 0 ? 906 : tag)), ("free", 1),
                    ("status", Math.Max(0, ReadIntValue(values, "status", 0))),
                    ("page", Math.Max(1, ReadIntValue(values, "page", 1))),
                    ("page_size", Math.Max(1, size == 0 ? 20 : size)), ("clientver", 20789)), request.Params);
                break;
            case "/longaudio/search":
                var searchSize = ReadIntValue(values, "pagesize", 30);
                Copy(D(("area_code", 1), ("albumhide", 1), ("com_user_type", 0), ("privilegefilter", 0), ("dopicfull", 1),
                    ("filter", 12), ("platform", "AndroidFilter"), ("tag", "em"), ("recver", 2), ("iscorrection", 1),
                    ("search_ability", 223), ("sec_aggre", 1), ("sec_aggre_bitmap", 0), ("mode_ability", 1),
                    ("nocollect", 1), ("user_type", 0),
                    ("userid", ReadTextValue(values, "userid") ?? (request.Cookies.TryGetValue("userid", out var id) ? id : CookieStore.Get("userid")) ?? "0"),
                    ("keyword", ReadTextValue(values, "keywords") ?? ReadTextValue(values, "keyword") ?? string.Empty),
                    ("page", Math.Max(1, ReadIntValue(values, "page", 1))),
                    ("pagesize", Math.Max(1, searchSize == 0 ? 30 : searchSize)), ("clientver", 20789)), request.Params);
                break;
            case "/longaudio/tag/list":
                request.Params["platform"] = "android";
                request.Params["clientver"] = 20789;
                break;
        }
        return SendAsync(request, cancellationToken);
    }
}
