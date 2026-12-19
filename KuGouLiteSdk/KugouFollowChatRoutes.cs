using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private async Task<KugouResponse> InvokeFollowChatAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        int Number(string name, int fallback = 0) => ReadIntValue(values, name, fallback);
        bool Truthy(string name) => values.TryGetValue(name, out var item) && item is not null &&
            item is not false && item.ToString() is not ("" or "0");
        var target = ReadLongValue(values, "tuid", 0);
        var tag = Text("tag");
        if (tag.Length == 0 && target == 0) throw new ArgumentException("A recipient or conversation tag is required.", nameof(values));
        var type = Number("msgtype", 201);
        var alert = Text("alert");
        var url = Text("url");
        var message = D(("msgtype", type), ("alert", alert), ("nickname", Text("nickname")),
            ("source", Number("source")), ("follow_source", Number("follow_source")), ("nt", Text("nt")));
        if (Text("location") is { Length: > 0 } location) message["location"] = location;
        if (Number("groupid") != 0) message["groupid"] = Number("groupid");
        var original = Truthy("is_original") || Truthy("isOriginal");
        if (type == 202)
        {
            message["alert"] = alert.Length > 0 ? alert : "[图片]";
            if (url.Length == 0) url = await UploadChatImageAsync(values, original, cancellationToken).ConfigureAwait(false);
            message["url"] = url;
            if (Number("width") != 0) message["width"] = Number("width");
            if (Number("height") != 0) message["height"] = Number("height");
            message["isOriginal"] = original;
            var originalSize = Number("original_size", Number("originalSize"));
            if (original && originalSize != 0) message["originalSize"] = originalSize;
        }
        else if (type == 205)
        {
            if (url.Length == 0 || Text("thumbUrl").Length == 0) throw new ArgumentException("Emoji URL and thumbnail are required.", nameof(values));
            message["alert"] = alert.Length > 0 ? alert : "[表情]";
            message["url"] = url;
            message["thumbUrl"] = Text("thumbUrl");
        }
        else if (type == 201)
        {
            if (alert.Length == 0) throw new ArgumentException("Text message content is required.", nameof(values));
        }
        else
        {
            if (url.Length > 0) message["url"] = url;
            if (Text("thumbUrl") is { Length: > 0 } thumb) message["thumbUrl"] = thumb;
            if (Number("timelen") != 0) message["timelen"] = Number("timelen");
            if (alert.Length == 0 && url.Length == 0) throw new ArgumentException("Message content or URL is required.", nameof(values));
        }
        if (Text("fakeid") is { Length: > 0 } fakeid) message["fakeid"] = fakeid;
        var body = tag.Length > 0 ? D(("tag", tag)) : D(("tuid", target));
        if (Text("source_path", Text("ingress")) is { Length: > 0 } ingress) body["ingress"] = ingress;
        if (Truthy("retry")) body["retry"] = 1;
        body["message"] = message;
        var request = new KugouRequest { Path = "/v1/chat/send", Method = HttpMethod.Post, Body = KugouCrypto.ToJson(body).Replace("/", "\\/") };
        request.Headers["x-router"] = "msg.mobile.kugou.com";
        request.Headers["User-Agent"] = $"Android15-AndroidPhone-{KugouConstants.LiteClientVersion}-201-0-ChatSend-wifi";
        request.Headers["Content-Type"] = "text/plain; charset=UTF-8";
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> UploadChatImageAsync(Dictionary<string, object?> values, bool original, CancellationToken cancellationToken)
    {
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        string Cookie(string name, string fallback = "") => Text("cookie:" + name, CookieStore.Get(name) ?? fallback);
        byte[] image;
        if (values.TryGetValue("data", out var data) && data is byte[] bytes) image = bytes;
        else
        {
            var encoded = Text("imgFile");
            if (encoded.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && encoded.IndexOf(',') is var index && index >= 0)
                encoded = encoded[(index + 1)..];
            try { image = Convert.FromBase64String(encoded); }
            catch (FormatException exception) { throw new ArgumentException("Invalid image data.", nameof(values), exception); }
        }
        if (image.Length == 0) throw new ArgumentException("Image data is required.", nameof(values));
        var token = Text("token", Cookie("token"));
        var userid = Text("userid", Cookie("userid", "0"));
        var mid = Cookie("KUGOU_API_MID", Text("mid"));
        var dfid = Cookie("dfid", Text("dfid", "-"));
        var uuid = Text("uuid", "-");
        var authUrl = Text("bss_auth_url", Text("bssAuthUrl", "https://encounter.kugou.com/v1/upload/auth"));
        if (!Uri.TryCreate(authUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host.Equals("kugou.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".kugou.com", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Upload authorization URL must use HTTPS on kugou.com.", nameof(values));
        var auth = new KugouRequest { Path = uri.AbsoluteUri, Method = HttpMethod.Get, ClearDefaultParams = true };
        Copy(D(("bucket", "imagemsg"), ("filename", ""), ("method", "POST"), ("loginType", token.Length > 0 ? 1 : 0),
            ("buVerifyCode", KugouCrypto.Md5Hex($"{KugouConstants.LiteAppId}imagemsgb8a37aa141c842f9")),
            ("extranet", 1), ("userid", userid), ("token", token), ("version", KugouConstants.LiteClientVersion),
            ("dfid", dfid), ("mid", mid), ("uuid", uuid), ("appid", KugouConstants.LiteAppId),
            ("clientver", KugouConstants.LiteClientVersion), ("clienttime", DateTimeOffset.UtcNow.ToUnixTimeSeconds())), auth.Params);
        auth.Headers["x-router"] = "bsstrackercdngz.kugou.com";
        auth.Headers["Host"] = "gateway.kugou.com";
        var authResponse = await SendAsync(auth, cancellationToken).ConfigureAwait(false);
        using var authJson = authResponse.TryParseJson();
        if (authJson is null || !authJson.RootElement.TryGetProperty("data", out var authData) ||
            TryReadString(authData, "authorization") is not { Length: > 0 } authorization)
            throw new InvalidDataException("Chat image upload authorization failed.");
        var upload = new KugouRequest
        {
            BaseUri = new Uri("https://bssul.service.kugou.com"), Path = "/v3/upload",
            Method = HttpMethod.Post, ClearDefaultParams = true, NotSignature = true, Body = image
        };
        Copy(D(("bucket", "imagemsg"), ("authorization", authorization), ("extendname", Text("extendname", "jpg").TrimStart('.')),
            ("userid", userid), ("token", token), ("dfid", dfid), ("mid", mid), ("appid", KugouConstants.LiteAppId),
            ("clientver", KugouConstants.LiteClientVersion), ("body_empty", 1)), upload.Params);
        upload.Params["signature"] = KugouCrypto.SignatureAndroidParams(upload.Params, "");
        upload.Headers["Authorization"] = authorization;
        upload.Headers["Content-Type"] = "application/octet-stream";
        upload.Headers["User-Agent"] = $"Android15-AndroidPhone-{KugouConstants.LiteClientVersion}-201-0-UploadImageChatMsg-wifi";
        var result = await SendAsync(upload, cancellationToken).ConfigureAwait(false);
        using var json = result.TryParseJson();
        if (json is null || TryReadInt32(json.RootElement, "status") != 1 ||
            !json.RootElement.TryGetProperty("data", out var uploaded) ||
            TryReadString(uploaded, "x-bss-filename") is not { Length: > 0 } filename ||
            TryReadString(uploaded, "x-bss-bucket") is not { Length: > 0 } bucket)
            throw new InvalidDataException("Chat image upload failed.");
        return $"http://{bucket}.{(original ? "bssdlbig.kugou.com" : "bssdl.kugou.com")}/{filename}";
    }
}
