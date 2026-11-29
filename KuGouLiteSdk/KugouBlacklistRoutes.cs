using System.Collections;
using System.Text;
using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesBlacklistRoute(string route) => route.ToLowerInvariant() is
        "/blacklist" or "/blacklist/list" or "/user/batch/union/vipinfo";

    private Task<KugouResponse> InvokeBlacklistRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string? Value(string key) => ReadTextValue(values, key);
        string? Cookie(string key) => Value("cookie:" + key) ?? CookieStore.Get(key);
        var normalized = route.ToLowerInvariant();
        var request = new KugouRequest { Path = KugouApiCatalog.Get(route).Upstream, Method = HttpMethod.Post };
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        if (normalized == "/user/batch/union/vipinfo")
        {
            object? raw = null;
            foreach (var name in new[] { "useridlist", "userids", "userid_list" })
                if (values.TryGetValue(name, out raw) && raw is not null) break;
            IEnumerable<string> ids = raw switch
            {
                JsonElement element when element.ValueKind == JsonValueKind.Array => element.EnumerateArray().Select(x => x.ToString()).ToArray(),
                IEnumerable list when raw is not string => list.Cast<object?>().Select(x => x?.ToString() ?? string.Empty),
                _ => (raw?.ToString() ?? string.Empty).Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            };
            var userIds = ids.Select(id => long.TryParse(id, out var n) ? n : 0).Where(id => id > 0).Distinct().Take(20).ToArray();
            if (userIds.Length == 0)
                return Task.FromResult(new KugouResponse(System.Net.HttpStatusCode.OK, Encoding.UTF8.GetBytes("{\"status\":1,\"error_code\":0,\"data\":{\"busi_vip\":{}}}"),
                    Array.Empty<string>(), new Dictionary<string, string>()));
            var body = D(("get_type", Value("get_type") ?? "2"), ("busi_type", Value("busi_type") ?? "concept"),
                ("useridlist", userIds), ("clientappid", Value("clientappid") ?? Cookie("appid") ?? string.Empty));
            var userId = Value("kugouid") ?? Value("userid") ?? Cookie("userid");
            if (long.TryParse(userId, out var number) && number > 0) body["kugouid"] = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var token = Value("clienttoken") ?? Value("token") ?? Cookie("token");
            if (!string.IsNullOrEmpty(token)) body["clienttoken"] = token;
            request.Body = body;
            request.Headers["Content-Type"] = "application/json; charset=utf-8";
        }
        else
        {
            var userId = long.TryParse(Value("userid") ?? Cookie("userid"), out var parsed) ? parsed : 0;
            var token = Value("token") ?? Cookie("token") ?? string.Empty;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var label = Value("label") == "singer" ? "singer" : "song";
            var body = D(("userid", userId), ("source", ReadIntValue(values, "source", label == "song" ? 3 : 4)),
                ("label", label), ("p", KugouCrypto.RsaRawEncryptHex(D(("clienttime", now), ("token", token)))));
            if (normalized == "/blacklist/list")
            {
                body["page"] = ReadIntValue(values, "page", 1);
                body["pagesize"] = Math.Min(ReadIntValue(values, "pagesize", 30), 500);
            }
            else
            {
                object items;
                if (values.TryGetValue("items", out var supplied) && supplied is not null)
                {
                    if (supplied is string text)
                    {
                        using var json = JsonDocument.Parse(text);
                        if (json.RootElement.ValueKind != JsonValueKind.Array || json.RootElement.GetArrayLength() == 0)
                            throw new ArgumentException("items must be a nonempty array.", nameof(values));
                        items = json.RootElement.Clone();
                    }
                    else items = supplied;
                }
                else
                {
                    var itemKey = label == "song" ? (Value("hash") ?? string.Empty).ToLowerInvariant() : Value("singerid") ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(itemKey))
                        throw new ArgumentException("A song hash or singer ID is required.", nameof(values));
                    var detail = D(("n", Value("name") ?? string.Empty));
                    if (label == "song") detail["m"] = Value("mixsongid") ?? string.Empty;
                    detail["t"] = now.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    items = new[] { D(("k", itemKey), ("v", KugouCrypto.ToJson(detail))) };
                }
                body["items"] = items;
                body["action"] = ReadBoolValue(values, "isDelete") ? "delete" : "add";
            }
            request.Body = body;
            request.Headers["KG-TID"] = Value("moduleId") ?? "473";
        }
        return SendAsync(request, cancellationToken);
    }
}
