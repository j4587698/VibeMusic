using System.Text.Json;
using System.Text.RegularExpressions;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private Task<KugouResponse> InvokeImportPlaylistRouteAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var input = new Dictionary<string, object?>(values, StringComparer.Ordinal);
        if (input.TryGetValue("body", out var rawBody) && rawBody is not null && rawBody is not string)
        {
            using var json = JsonDocument.Parse(KugouCrypto.ToJson(rawBody));
            if (json.RootElement.ValueKind == JsonValueKind.Object)
                foreach (var property in json.RootElement.EnumerateObject())
                    input[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.Clone();
        }
        string Text(string name, string fallback = "") => ReadTextValue(input, name) is { Length: > 0 } value ? value : fallback;
        int Number(string name, int fallback = 0)
        {
            var value = ReadIntValue(input, name, fallback);
            return value == 0 ? fallback : value;
        }
        var user = Text("userid", Text("cookie:userid", CookieStore.Get("userid") ?? ""));
        var token = Text("token", Text("cookie:token", CookieStore.Get("token") ?? ""));
        var operation = Text("operation");
        var body = D(("userid", user), ("token", token));
        string path;
        switch (operation)
        {
            case "add_task":
                path = "/assetservice/import/v1/add_task";
                var type = Number("task_type");
                body["source"] = Number("source", 3);
                body["task_type"] = type;
                if (type == 0) body["url"] = Text("url");
                else
                {
                    body["listid"] = ReadLongValue(input, "listid", 0);
                    if (Text("list_name") is { Length: > 0 } name) body["list_name"] = name;
                    body["task_sn"] = Text("task_sn", user + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                }
                break;
            case "submit_img":
                path = "/assetservice/import/v1/submit_img";
                body["img_base64"] = Regex.Replace(Text("img_base64"), "^data:image/[^;]+;base64,", "");
                body["task_sn"] = Text("task_sn");
                break;
            case "task_count":
                path = "/assetservice/import/v1/task_count";
                body["classify"] = Number("classify", 1);
                break;
            case "query_task_status":
                path = "/assetservice/import/v1/query_task_status";
                var ids = new List<long>();
                if (input.TryGetValue("ids", out var rawIds) && rawIds is not null)
                {
                    var raw = rawIds is string s ? s : KugouCrypto.ToJson(rawIds);
                    try
                    {
                        using var json = JsonDocument.Parse(raw);
                        if (json.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var id in json.RootElement.EnumerateArray())
                                if (long.TryParse(id.ToString(), out var number)) ids.Add(number);
                        }
                        else if (long.TryParse(json.RootElement.ToString(), out var single)) ids.Add(single);
                    }
                    catch (JsonException)
                    {
                        foreach (var item in raw.Split(','))
                            if (long.TryParse(item.Trim(), out var number)) ids.Add(number);
                    }
                }
                body["ids"] = ids;
                break;
            case "query_task":
                path = "/pubsongs/v1/query_task";
                body["listid"] = Text("listid");
                body["page"] = Math.Max(1, Number("page", 1));
                body["pagesize"] = Math.Max(1, Number("pagesize", 30));
                body["show_missed"] = ReadIntValue(input, "show_missed", 1) == 0 ? 0 : 1;
                break;
            default:
                throw new ArgumentException("Unsupported playlist import operation.", nameof(values));
        }
        var request = new KugouRequest
        {
            BaseUri = new Uri("https://gateway.kugou.com"), Path = path, Method = HttpMethod.Post,
            ClearDefaultParams = true, Body = body
        };
        Copy(D(("appid", KugouConstants.LiteAppId.ToString()), ("clientver", KugouConstants.LiteClientVersion.ToString()),
            ("clienttime", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()),
            ("mid", Text("mid", Text("cookie:KUGOU_API_MID", CookieStore.Get("KUGOU_API_MID") ?? "-"))),
            ("uuid", Text("uuid", Text("cookie:uuid", CookieStore.Get("uuid") ?? "-"))),
            ("dfid", Text("dfid", Text("cookie:dfid", CookieStore.Get("dfid") ?? "-")))), request.Params);
        request.Headers["Content-Type"] = "application/json;charset=utf-8";
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return SendAsync(request, cancellationToken);
    }
}
