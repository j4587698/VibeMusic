using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private async Task<KugouResponse> InvokeQrAuthorizationAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var qrcode = ReadTextValue(values, "qrcode");
        if (string.IsNullOrEmpty(qrcode) || !Regex.IsMatch(qrcode, "^[A-Za-z0-9_-]+$"))
            throw new ArgumentException("A valid QR code key is required.", nameof(values));
        string? Cookie(string name) => ReadTextValue(values, "cookie:" + name) ?? CookieStore.Get(name);
        var userid = Cookie("userid");
        var token = Cookie("token");
        if (string.IsNullOrEmpty(userid) || string.IsNullOrEmpty(token))
            throw new ArgumentException("A logged-in user is required for QR authorization.", nameof(values));
        var appId = ReadIntValue(values, "appid", KugouConstants.LiteAppId);
        var body = D(("plat", ReadIntValue(values, "plat", 1) == 2 ? 2 : 1), ("userid", userid),
            ("token", token), ("qrcode", qrcode), ("type", 1));
        async Task<KugouResponse> Send(string path)
        {
            var request = new KugouRequest
            {
                BaseUri = new Uri("https://login-user.kugou.com"), Path = path, Method = HttpMethod.Post,
                EncryptType = KugouEncryptType.Web, Body = body
            };
            Copy(D(("appid", appId), ("srcappid", KugouConstants.SourceAppId), ("clientver", KugouConstants.LiteClientVersion)), request.Params);
            request.Headers["Content-Type"] = "application/json";
            foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
                request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
            return await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        bool IsMatching(JsonObject response) =>
            response["status"]?.ToString() == "1" && response["data"]?["userid"]?.ToString() == userid;
        var result = await Send("/v2/scan").ConfigureAwait(false);
        var json = JsonNode.Parse(result.BodyText) as JsonObject ?? throw new InvalidDataException("Invalid QR scan response.");
        if (IsMatching(json))
        {
            result = await Send("/v2/authorize").ConfigureAwait(false);
            json = JsonNode.Parse(result.BodyText) as JsonObject ?? throw new InvalidDataException("Invalid QR authorization response.");
        }
        var authorized = IsMatching(json);
        var data = json["data"] as JsonObject ?? new JsonObject();
        data["qrcode"] = qrcode;
        data["appid"] = appId;
        data["authorized"] = authorized;
        json["data"] = data;
        return result.WithBodyText(json.ToJsonString());
    }
}
