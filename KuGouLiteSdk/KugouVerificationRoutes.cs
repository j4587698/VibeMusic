namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesVerificationRoute(string route) => route.ToLowerInvariant() is
        "/get/verify/info" or "/captcha/verify/info" or "/verify/user/info" or "/captcha/verify/submit" or "/sidedt";

    private Task<KugouResponse> InvokeVerificationRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string Text(string key, string fallback = "") => ReadTextValue(values, key) is { Length: > 0 } value ? value : fallback;
        string Cookie(string key, string fallback = "") => Text("cookie:" + key, CookieStore.Get(key) ?? fallback);
        var user = long.TryParse(Text("userid", Cookie("userid", "0")), out var id) ? id : 0;
        var info = route.Equals("/get/verify/info", StringComparison.OrdinalIgnoreCase) || route.Equals("/captcha/verify/info", StringComparison.OrdinalIgnoreCase);
        var body = D(("eventid", Text("eventid")), ("userid", user), ("platid", ReadIntValue(values, "platid", 2)),
            ("wasm", 1), ("i", ""));
        if (info)
        {
            body["rtype"] = 1;
            body["sid"] = "";
            body["edt"] = "";
        }
        else
        {
            var sid = Text("sid");
            var edt = Text("edt");
            if (route.Equals("/sidedt", StringComparison.OrdinalIgnoreCase))
                (sid, edt) = KugouSimulateGenerator.Generate(Text("mid", Cookie("KUGOU_API_MID", "0")),
                    Text("userid", Cookie("userid", "0")), Text("dfid", Cookie("dfid", "0")), Cookie("KUGOU_API_WEBGL"));
            body["sid"] = Uri.UnescapeDataString(sid);
            body["edt"] = Uri.UnescapeDataString(edt);
            var type = ReadIntValue(values, "v_type", 23);
            body["v_type"] = type;
            if (type is 23 or 32)
            {
                var code = Text("verifycode");
                var encrypted = KugouCrypto.AesEncryptHex(type == 23 ? D() : D(("code", code)));
                body[type == 23 ? "verifycode" : "code"] = Uri.UnescapeDataString(code);
                body["pk"] = KugouCrypto.RsaRawEncryptHex(D(("key", encrypted.Key)));
                body["params"] = encrypted.CipherHex;
            }
        }
        var request = new KugouRequest
        {
            BaseUri = info ? null : new Uri("https://verifyservice.kugou.com"),
            Path = info ? "/verifyservice/v3/get_verify_info" : "/v4/verify_user_info", Method = HttpMethod.Post, Body = body
        };
        if (!info) request.Params["clientver"] = 11510;
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return SendAsync(request, cancellationToken);
    }
}
