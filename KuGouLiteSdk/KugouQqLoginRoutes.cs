using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesQqQrRoute(string route) => route.Equals("/login/qq/qr/create", StringComparison.OrdinalIgnoreCase) ||
        route.Equals("/login/qq/qr/check", StringComparison.OrdinalIgnoreCase);

    private async Task<KugouResponse> InvokeQqQrRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        const string clientId = "101706348";
        const string userAgent = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Mobile Safari/537.36";
        var cookies = new Dictionary<string, string>(StringComparer.Ordinal);
        string Text(string name) => ReadTextValue(values, name) ?? "";
        void AddCookies(IEnumerable<string> headers)
        {
            foreach (var header in headers)
            {
                var part = header.Split(';')[0];
                var equals = part.IndexOf('=');
                if (equals > 0) cookies[part[..equals].Trim()] = part[(equals + 1)..];
            }
        }
        string CookieHeader() => string.Join("; ", cookies.Select(pair => pair.Key + "=" + pair.Value));
        async Task<(HttpStatusCode status, byte[] body, string? location)> Get(Uri uri, string referer)
        {
            if (uri.Scheme != Uri.UriSchemeHttps ||
                !(uri.Host.Equals("qq.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".qq.com", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("QQ login returned an untrusted URL.");
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            request.Headers.TryAddWithoutValidation("Referer", referer);
            if (cookies.Count > 0) request.Headers.TryAddWithoutValidation("Cookie", CookieHeader());
            using var response = await _qqHttpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.Headers.TryGetValues("Set-Cookie", out var headers)) AddCookies(headers);
            var responseBody = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode >= 400) throw new HttpRequestException($"QQ login HTTP status {(int)response.StatusCode}.");
            return (response.StatusCode, responseBody, response.Headers.Location?.OriginalString);
        }
        KugouResponse Local(object body) => new(HttpStatusCode.OK, Encoding.UTF8.GetBytes(KugouCrypto.ToJson(body)), Array.Empty<string>(), new Dictionary<string, string>());
        if (route.Equals("/login/qq/qr/create", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var authParams = D(("cancel_display", "1"), ("sdkp", "a"), ("display", "mobile"), ("format", "json"),
                ("sign", KugouCrypto.Md5Hex($"fe4a24d80fcf253a00676a808f62c2c6_{now}")), ("sdkv", "3.5.11.lite"),
                ("response_type", "token"), ("status_os", "11"), ("client_id", clientId), ("switch", "1"),
                ("status_version", "30"), ("show_download_ui", "true"), ("pf", "openmobile_android"), ("scope", "all"),
                ("compat_v", "1"), ("status_machine", "MEIZU+18+Pro"), ("style", "qr"), ("time", now),
                ("redirect_uri", "auth://tauth.qq.com/"));
            var auth = await Get(BuildUri(new Uri("https://openmobile.qq.com"), "/oauth2.0/m_authorize", authParams), "https://xui.ptlogin2.qq.com/").ConfigureAwait(false);
            var source = Regex.Match(Encoding.UTF8.GetString(auth.body), "src\\s*=\\s*\"([^\"]+)\"");
            if (!source.Success) throw new InvalidDataException("QQ authorization did not return a login URL.");
            var loginUrl = Regex.Replace(source.Groups[1].Value, @"\\x([0-9A-Fa-f]{2})",
                match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());
            if (!Uri.TryCreate(loginUrl, UriKind.Absolute, out var loginUri)) throw new InvalidDataException("Invalid QQ login URL.");
            await Get(loginUri, "https://xui.ptlogin2.qq.com/").ConfigureAwait(false);
            var sig = cookies.GetValueOrDefault("pt_login_sig") ?? "";
            var qrParams = D(("s", 8), ("e", 0), ("appid", 716027609), ("type", 0), ("t", Random.Shared.NextDouble()), ("daid", 381), ("pt_3rd_aid", clientId));
            var qr = await Get(BuildUri(new Uri("https://xui.ptlogin2.qq.com"), "/ssl/ptqrshow", qrParams), loginUrl).ConfigureAwait(false);
            var qrsig = cookies.GetValueOrDefault("qrsig");
            if (string.IsNullOrEmpty(qrsig)) throw new InvalidDataException("QQ QR response omitted its signature.");
            var hash = 0;
            foreach (var character in qrsig) hash = unchecked(hash + (hash << 5) + character);
            return Local(D(("qrcode", Convert.ToBase64String(qr.body)), ("qrsig", qrsig), ("ptqrtoken", hash & int.MaxValue),
                ("pt_login_sig", sig), ("pt_openlogin_data", Uri.EscapeDataString(loginUri.Query.TrimStart('?'))),
                ("xlogin_url", loginUrl), ("cookie", CookieHeader())));
        }
        var initialCookie = Text("cookie");
        AddCookies(initialCookie.Split(';'));
        var loginSig = Text("pt_login_sig");
        if (!cookies.ContainsKey("pt_login_sig") && loginSig.Length > 0) cookies["pt_login_sig"] = loginSig;
        var login = Text("xlogin_url");
        var qrSig = Text("qrsig");
        var token = Text("ptqrtoken");
        var openLogin = Text("pt_openlogin_data");
        if (qrSig.Length == 0 || token.Length == 0 || loginSig.Length == 0 || openLogin.Length == 0 ||
            !cookies.ContainsKey("qrsig") || !Uri.TryCreate(login, UriKind.Absolute, out var loginUriCheck) ||
            loginUriCheck.Scheme != Uri.UriSchemeHttps || !loginUriCheck.Host.EndsWith(".qq.com", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("QQ QR session fields are missing or invalid.", nameof(values));
        var pollParams = D(("u1", "http://connect.qq.com"), ("from_ui", 1), ("type", 1), ("ptlang", 2052),
            ("ptqrtoken", token), ("daid", 381), ("aid", 716027609), ("pt_3rd_aid", clientId),
            ("pt_openlogin_data", Uri.UnescapeDataString(openLogin)), ("device", 2), ("ptopt", 1), ("pt_uistyle", 35),
            ("jsver", "v1.36.0"), ("login_sig", loginSig), ("r", Random.Shared.NextDouble()));
        var poll = await Get(BuildUri(new Uri("https://xui.ptlogin2.qq.com"), "/ssl/ptqrlogin", pollParams), login).ConfigureAwait(false);
        var callback = Regex.Match(Encoding.UTF8.GetString(poll.body), @"ptuiCB\((.+)\)");
        if (!callback.Success) throw new InvalidDataException("Invalid QQ QR polling response.");
        var parts = Regex.Matches(callback.Groups[1].Value, "'([^']*)'").Select(match => match.Groups[1].Value).ToArray();
        if (parts.Length < 5) throw new InvalidDataException("Invalid QQ QR callback.");
        var code = parts[0];
        if (code != "0")
            return Local(D(("status", code == "66" ? "wait" : code == "65" ? "expired" : code),
                ("qrsig", qrSig), ("ptqrtoken", token), ("msg", parts[4])));
        string openid = "", access = "";
        void Extract(string source)
        {
            var id = Regex.Match(source, @"openid[""']?[:=][""']?([^&""'\s#]+)");
            var tokenMatch = Regex.Match(source, @"access_token[""']?[:=][""']?([^&""'\s#]+)");
            if (id.Success) openid = Uri.UnescapeDataString(id.Groups[1].Value);
            if (tokenMatch.Success) access = Uri.UnescapeDataString(tokenMatch.Groups[1].Value);
        }
        var next = parts[2];
        for (var hop = 0; hop < 10; hop++)
        {
            Extract(next);
            if (openid.Length > 0 && access.Length > 0) break;
            if (!Uri.TryCreate(next, UriKind.Absolute, out var nextUri)) throw new InvalidDataException("Invalid QQ redirect URL.");
            var redirected = await Get(nextUri, login).ConfigureAwait(false);
            if (redirected.location is null)
            {
                Extract(Encoding.UTF8.GetString(redirected.body));
                break;
            }
            next = Uri.TryCreate(redirected.location, UriKind.Absolute, out var absolute)
                ? absolute.AbsoluteUri : new Uri(nextUri, redirected.location).AbsoluteUri;
        }
        if (openid.Length == 0 || access.Length == 0) throw new InvalidDataException("QQ login did not return authorization credentials.");
        var loginValues = new Dictionary<string, object?>(values, StringComparer.Ordinal) { ["openid"] = openid, ["access_token"] = access };
        return await InvokeQqLoginAsync(loginValues, cancellationToken).ConfigureAwait(false);
    }

    private async Task<KugouResponse> InvokeQqLoginAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var openid = ReadTextValue(values, "openid");
        var accessToken = ReadTextValue(values, "access_token");
        if (string.IsNullOrEmpty(openid) || string.IsNullOrEmpty(accessToken))
            throw new ArgumentException("QQ openid and access token are required.", nameof(values));
        string Cookie(string name, string fallback = "") => ReadTextValue(values, "cookie:" + name) ?? CookieStore.Get(name) ?? fallback;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var encrypt = KugouCrypto.AesEncryptHex(D(("access_token", accessToken)));
        var guid = Cookie("KUGOU_API_GUID");
        var mac = Cookie("KUGOU_API_MAC");
        var dev = Cookie("KUGOU_API_DEV");
        var body = D(("dev", dev), ("force_login", 1), ("partnerid", 1), ("clienttime_ms", now),
            ("t1", KugouCrypto.AesEncryptHex($"|{now}", "5e4ef500e9597fe004bd09a46d8add98", "04bd09a46d8add98")),
            ("t2", KugouCrypto.AesEncryptHex($"{guid}|0f607264fc6318a92b9e13c65db7cd3c|{mac}|{dev}|{now}", "fd14b35e3f81af3817a20ae7adae7020", "17a20ae7adae7020")),
            ("t3", "MCwwLDAsMCwwLDAsMCwwLDA="), ("third_appid", "101706348"), ("openid", openid),
            ("params", encrypt.CipherHex),
            ("pk", KugouCrypto.RsaRawEncryptHex(D(("clienttime_ms", now), ("key", encrypt.Key))).ToUpperInvariant()));
        var request = new KugouRequest { Path = "/v6/login_by_openplat", Method = HttpMethod.Post, Body = body };
        request.Headers["x-router"] = "login.user.kugou.com";
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        var json = JsonNode.Parse(response.BodyText) as JsonObject ?? throw new InvalidDataException("Invalid QQ login response.");
        if (json["status"]?.ToString() != "1") return response;
        var data = json["data"] as JsonObject ?? throw new InvalidDataException("QQ login response has no data.");
        var cipher = data["secu_params"]?.GetValue<string>();
        if (string.IsNullOrEmpty(cipher)) throw new InvalidDataException("QQ login response has no encrypted credentials.");
        var plaintext = KugouCrypto.AesDecryptHex(cipher, encrypt.Key);
        try
        {
            if (JsonNode.Parse(plaintext) is JsonObject decrypted)
                foreach (var entry in decrypted) data[entry.Key] = entry.Value?.DeepClone();
            else data["token"] = plaintext;
        }
        catch (JsonException) { data["token"] = plaintext; }
        ApplyJsonCookies(plaintext, DateTimeOffset.UtcNow);
        using var dataJson = JsonDocument.Parse(data.ToJsonString());
        foreach (var name in new[] { "t1", "userid", "vip_type", "vip_token" }) SetCookieFromJson(dataJson.RootElement, name);
        return response.WithBodyText(json.ToJsonString());
    }
}
