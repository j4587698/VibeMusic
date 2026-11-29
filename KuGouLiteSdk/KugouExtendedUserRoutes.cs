namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesExtendedUserRoute(string route) => route.ToLowerInvariant() is
        "/user/fans" or "/user/follow/add" or "/user/follow/del" or "/user/friends" or "/user/info" or
        "/user/purchased/albums" or "/user/purchased/songs" or "/user/update" or "/user/grade/info" or
        "/user/preference" or "/user/preference/update";

    private Task<KugouResponse> InvokeExtendedUserRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var definition = KugouApiCatalog.Get(route);
        var normalizedRoute = definition.Route.ToLowerInvariant();
        string? Value(string key) => ReadTextValue(values, key);
        string? Cookie(string key) => Value("cookie:" + key) ?? CookieStore.Get(key);
        var userId = long.TryParse(Value("userid") ?? Cookie("userid"), out var parsedUserId) ? parsedUserId : 0;
        var token = Value("token") ?? Cookie("token") ?? string.Empty;
        var mid = Value("mid") ?? Cookie("KUGOU_API_MID") ?? string.Empty;
        var dfid = Value("dfid") ?? Cookie("dfid") ?? "-";
        var seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var request = new KugouRequest { Path = definition.Upstream, Method = HttpMethod.Post };
        if (definition.Router is not null)
            request.Headers["x-router"] = definition.Router;
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        foreach (var header in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "header:"))
            request.Headers[header.Key] = KugouCrypto.FormatValueForQuery(header.Value);

        if (normalizedRoute is "/user/fans" or "/user/friends" or "/user/follow/add" or "/user/follow/del")
        {
            var follow = normalizedRoute is "/user/follow/add" or "/user/follow/del";
            var target = ReadLongValue(values, "tuid", ReadLongValue(values, "t_userid", 0));
            if (follow && target <= 0)
                throw new ArgumentException("A positive target user ID is required.", nameof(values));
            var encrypted = follow
                ? D(("clienttime", seconds), ("token", token), ("t_userid", target))
                : D(("clienttime", seconds), ("token", token));
            var body = D(("userid", userId), ("dfid", dfid), ("appid", KugouConstants.LiteAppId),
                ("clientver", KugouConstants.LiteClientVersion), ("mid", mid), ("clienttime", seconds),
                ("key", KugouCrypto.SignParamsKey(seconds)),
                ("p", KugouCrypto.RsaRawEncryptHex(encrypted).ToUpperInvariant()));
            if (follow)
            {
                body["source"] = ReadIntValue(values, "source", 0);
                request.Headers["User-Agent"] = $"Android15-AndroidPhone-{KugouConstants.LiteClientVersion}-201-0-User-wifi";
                request.Headers["Content-Type"] = "text/plain; charset=ISO-8859-1";
                request.Headers["KG-FAKE"] = userId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                request.Headers["KG-FAKE-TYPE"] = "0,0";
                request.Headers["KG-FAKE-SUBTYPE"] = "0,0";
                request.Headers["KG-RFB"] = "0";
            }
            else
            {
                body["plat"] = 1;
                body["nickimg"] = 1;
            }
            request.Body = body;
            request.Params["dfid"] = dfid;
            request.ClearDefaultParams = true;
            request.NotSignature = true;
        }
        else if (normalizedRoute == "/user/info")
        {
            var milliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            request.Body = D(("p", KugouCrypto.RsaRawEncryptHex(D(("clienttime", milliseconds), ("token", token))).ToUpperInvariant()),
                ("appid", KugouConstants.LiteAppId), ("mid", mid), ("clientver", KugouConstants.LiteClientVersion),
                ("source", 0), ("clienttime", milliseconds), ("uuid", "-"), ("userid", userId),
                ("key", KugouCrypto.SignParamsKey(milliseconds)));
            request.Headers["Host"] = "relation.user.kugou.com";
        }
        else if (normalizedRoute == "/user/update")
        {
            var data = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var field in new[] { "nickname", "sex", "birthday", "photo", "province", "city", "memo", "signature", "tags" })
            {
                var value = Value(field);
                if (value is not null && (value.Length > 0 || field is "birthday" or "signature" or "tags"))
                    data[field] = value;
            }
            if (data.Count == 0)
                throw new ArgumentException("At least one profile field is required.", nameof(values));
            request.Body = D(("clienttime", seconds), ("appid", KugouConstants.LiteAppId),
                ("clientver", KugouConstants.LiteClientVersion), ("mid", mid), ("uuid", "-"), ("userid", userId),
                ("key", KugouCrypto.SignParamsKey(seconds)),
                ("p", KugouCrypto.RsaRawEncryptHex(D(("clienttime", seconds), ("token", token))).ToUpperInvariant()), ("data", data));
            request.ClearDefaultParams = true;
            request.NotSignature = true;
        }
        else if (normalizedRoute == "/user/grade/info")
        {
            const int gradeVersion = 10597;
            var report = values.TryGetValue("d_sec", out var dSec) && dSec is not null &&
                values.TryGetValue("diff_sec", out var diffSec) && diffSec is not null;
            var body = D(("mid", mid), ("type", ReadIntValue(values, "type", 1)),
                ("uuid", Value("uuid") ?? Cookie("uuid") ?? Cookie("KUGOU_API_GUID") ?? "-"), ("userid", userId));
            if (report)
            {
                var elapsed = ReadLongValue(values, "d_sec", 0);
                var delta = ReadLongValue(values, "diff_sec", 0);
                var yearType = ReadIntValue(values, "y_type", 0);
                var monthType = ReadIntValue(values, "m_type", 0);
                body["p"] = KugouCrypto.RsaRawEncryptHex(D(("token", token),
                    ("md5", KugouCrypto.Md5Hex($"{elapsed}{delta}{yearType}{monthType}")))).ToUpperInvariant();
                body["d_sec"] = elapsed;
                body["diff_sec"] = delta;
                body["y_type"] = yearType;
                body["m_type"] = monthType;
            }
            else
                body["p"] = KugouCrypto.RsaRawEncryptHex(D(("clienttime", seconds), ("userid", userId))).ToUpperInvariant();
            body["appid"] = KugouConstants.LiteAppId;
            body["clientver"] = gradeVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
            body["clienttime"] = seconds;
            body["key"] = KugouCrypto.SignParamsKey(seconds, clientVersion: gradeVersion);
            request.Body = body;
            request.Params["dfid"] = dfid;
            request.ClearDefaultParams = true;
            request.NotSignature = true;
            request.Headers["Content-Type"] = "text/plain; charset=ISO-8859-1";
            request.Headers["User-Agent"] = $"Android15-1070-{gradeVersion}-201-0-get_user_grade_info-wifi";
        }
        else if (normalizedRoute is "/user/preference" or "/user/preference/update")
        {
            var data = D();
            if (normalizedRoute == "/user/preference/update")
            {
                foreach (var field in new[] { "mode", "gender", "age", "lang", "style", "song_lang",
                    "stylerec_taglist", "wish_taglist", "inactive_taglist", "inactive_singerlist" })
                {
                    if (Value(field) is { } value) data[field] = value;
                }
                if (data.Count == 0)
                    throw new ArgumentException("At least one preference field is required.", nameof(values));
            }
            var session = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
            var aesKey = KugouCrypto.Md5Hex(session);
            var body = D(("plat", 1), ("userid", userId),
                ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("key", session), ("clienttime", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture))))),
                ("params", KugouCrypto.AesEncryptHex(D(("token", token)), aesKey, aesKey[^16..])));
            if (normalizedRoute == "/user/preference/update") body["data"] = data;
            request.Body = body;
            Copy(D(("appid", KugouConstants.LiteAppId), ("clientver", KugouConstants.LiteClientVersion),
                ("clienttime", seconds), ("mid", mid), ("dfid", dfid),
                ("uuid", Value("uuid") ?? Cookie("uuid") ?? Cookie("KUGOU_API_GUID") ?? "-")), request.Params);
            request.ClearDefaultParams = true;
            request.Headers["Content-Type"] = "application/json";
            var action = normalizedRoute == "/user/preference" ? "get_user_conf" : "update_user_conf";
            request.Headers["User-Agent"] = $"Android15-1070-{KugouConstants.LiteClientVersion}-201-0-{action}-wifi";
        }
        else
        {
            var songs = normalizedRoute == "/user/purchased/songs";
            var body = D(("appid", KugouConstants.LiteAppId), ("userid", userId), ("token", token),
                ("page", ReadIntValue(values, "page", 1)), ("pagesize", ReadIntValue(values, "pagesize", songs ? 50 : 15)),
                ("clientver", KugouConstants.LiteClientVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("deleted", 0));
            if (songs)
            {
                body["need_audio_info"] = 1;
                body["area_code"] = "1";
            }
            request.Body = body;
        }
        return SendAsync(request, cancellationToken);
    }
}
