using System.Text.Json;
using System.Text.Json.Nodes;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesDiscoveryCardRoute(string route) => route.ToLowerInvariant() is
        "/discovery/card/channel" or "/discovery/card/lab" or "/discovery/card/longaudio" or "/discovery/card/single" or "/discovery/card/recommend" or "/discovery/card/tag";

    private Task<KugouResponse> InvokeDiscoveryCardRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        if (route.Equals("/discovery/card/recommend", StringComparison.OrdinalIgnoreCase))
            return InvokeDiscoveryCardBatchAsync(values, cancellationToken);
        var id = route.ToLowerInvariant() switch
        {
            "/discovery/card/channel" => 3104,
            "/discovery/card/lab" => 3106,
            "/discovery/card/longaudio" => 3105,
            "/discovery/card/tag" => 3103,
            _ => ReadIntValue(values, "card_id", 0)
        };
        var request = BuildDiscoveryCardRequest(id, values, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        return SendAsync(request, cancellationToken);
    }

    private static readonly Dictionary<int, string> DiscoveryCardModules = new()
    {
        [3001] = "y_song_module_1", [3004] = "y_song_module_4", [3005] = "y_song_module_5",
        [3006] = "y_song_module_6", [3007] = "y_song_module_7", [3014] = "y_song_module_14",
        [3032] = "y_song_module_32", [3101] = "y_hot", [3102] = "y_tag", [3103] = "y_style",
        [3104] = "y_channel", [3105] = "y_longaudio", [3106] = "y_lab", [3107] = "y_aisong"
    };

    private async Task<KugouResponse> InvokeDiscoveryCardBatchAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        string Cookie(string name, string fallback = "") => Text("cookie:" + name, CookieStore.Get(name) ?? fallback);
        var cards = new List<int>();
        if (values.TryGetValue("cards", out var raw) && raw is string text)
            cards.AddRange(text.Split(',').Select(s => int.TryParse(s.Trim(), out var id) ? id : 0));
        else if (raw is not null)
        {
            using var parsed = JsonDocument.Parse(KugouCrypto.ToJson(raw));
            if (parsed.RootElement.ValueKind == JsonValueKind.Array)
                cards.AddRange(parsed.RootElement.EnumerateArray().Select(e => int.TryParse(e.ToString(), out var id) ? id : 0));
        }
        if (cards.Count == 0 && raw is not string)
        {
            cards.AddRange(new[] { 3007, 3032, 3014, 3104, 3101, 3001, 3006, 3102, 3004, 3005, 3103, 3105, 3106, 3107 }
                .Where(id => id != 3007 || Text("source_mixsong").Length > 0));
        }
        cards.RemoveAll(id => !DiscoveryCardModules.ContainsKey(id));
        if (cards.Count == 0) throw new ArgumentException("At least one known discovery card is required.", nameof(values));
        var requestedSize = ReadIntValue(values, "card_size", 3);
        var size = Math.Clamp(requestedSize == 0 ? 3 : requestedSize, 1, 3);
        var endpoint = Text("endpoint") == "listen" ? "listen" : "youth_recommend";
        var full = Text("full") is "1" or "true" or "True";
        var parse = Text("parse") is "1" or "true" or "True";
        var remaining = cards.ToList();
        var merged = new JsonArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        KugouResponse? last = null;
        JsonObject? lastJson = null;
        var rounds = 0;
        do
        {
            rounds++;
            var currentEndpoint = rounds == 1 ? endpoint : "listen";
            var batch = rounds == 1 && endpoint == "youth_recommend" ? cards : remaining.Take(size).ToList();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var subs = new List<Dictionary<string, object?>>();
            foreach (var id in batch)
            {
                var options = new Dictionary<string, object?>(values, StringComparer.Ordinal);
                options.Remove("pagesize");
                var sub = BuildDiscoveryCardRequest(id, options, now);
                var bodyText = sub.Body is null ? "" : KugouCrypto.ToJson(sub.Body);
                sub.Params["signature"] = KugouCrypto.SignatureAndroidParams(sub.Params, bodyText);
                var uri = BuildUri(sub.BaseUri!, sub.Path, sub.Params);
                subs.Add(D(("url", uri.AbsoluteUri), ("body", bodyText), ("method", sub.Method.Method),
                    ("headers", ""), ("module", DiscoveryCardModules[id])));
            }
            var body = D(("requests", subs));
            if (currentEndpoint == "youth_recommend" && values.TryGetValue("ufeature", out var feature) && feature is not null)
            {
                using var json = JsonDocument.Parse(KugouCrypto.ToJson(feature));
                if (json.RootElement.ValueKind == JsonValueKind.Array && json.RootElement.GetArrayLength() > 0)
                    body["ufeature"] = json.RootElement.Clone();
            }
            var request = new KugouRequest
            {
                BaseUri = new Uri("https://gateway.kugou.com"), Path = "/card/v1/pxy/" + currentEndpoint,
                Method = HttpMethod.Post, ClearDefaultParams = true, Body = body
            };
            Copy(D(("dfid", Cookie("dfid", "-")), ("mid", Cookie("KUGOU_API_MID", Cookie("mid"))),
                ("uuid", "-"), ("appid", "3116"), ("clientver", "11621"), ("clienttime", now),
                ("token", Cookie("token")), ("userid", Cookie("userid", "0"))), request.Params);
            if (currentEndpoint == "youth_recommend")
            {
                request.Params["card_size"] = size.ToString();
                request.Params["card_rank"] = string.Join(",", batch);
            }
            request.Headers["User-Agent"] = "Android16-1070-11621-130-0-DiscoveryCard-wifi";
            request.Headers["Content-Type"] = "application/json; charset=utf-8";
            foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
                request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
            last = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            lastJson = JsonNode.Parse(last.BodyText) as JsonObject;
            var responses = lastJson?["data"]?["responses"] as JsonArray;
            if (responses is null || responses.Count == 0) break;
            var returned = new HashSet<int>();
            foreach (var node in responses)
            {
                if (node is not JsonObject item || item["module"]?.GetValue<string>() is not { } module) continue;
                var matching = DiscoveryCardModules.FirstOrDefault(entry => entry.Value == module);
                if (matching.Key != 0) returned.Add(matching.Key);
                if (seen.Add(module)) merged.Add(item.DeepClone());
            }
            var next = remaining.Where(id => !returned.Contains(id)).ToList();
            if (next.Count == remaining.Count) break;
            remaining = next;
        }
        while (full && remaining.Count > 0 && rounds < cards.Count + 3);
        if (last is null) throw new InvalidOperationException("No discovery batch was sent.");
        if (lastJson?["data"] is JsonObject data)
        {
            if (full)
            {
                data["responses"] = merged;
                if (endpoint == "youth_recommend")
                    data["card_rank"] = new JsonArray(merged.Select(node =>
                        (JsonNode?)JsonValue.Create(DiscoveryCardModules.FirstOrDefault(entry => entry.Value == node?["module"]?.GetValue<string>()).Key.ToString()))
                        .ToArray());
                data["batch_count"] = rounds;
            }
            if (parse && data["responses"] is JsonArray responseList)
                foreach (var node in responseList)
                    if (node is JsonObject item && item["body"] is JsonValue value && value.TryGetValue<string>(out var responseBody))
                        try { item["body"] = JsonNode.Parse(responseBody); } catch (JsonException) { }
            return last.WithBodyText(lastJson.ToJsonString());
        }
        return last;
    }

    private KugouRequest BuildDiscoveryCardRequest(int id, Dictionary<string, object?> values, long now)
    {
        if (id is not (3001 or 3004 or 3005 or 3006 or 3007 or 3014 or 3032 or 3101 or 3102 or 3103 or 3104 or 3105 or 3106 or 3107))
            throw new ArgumentException("Unknown discovery card ID.", nameof(values));
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        string Cookie(string name, string fallback = "") => Text("cookie:" + name, CookieStore.Get(name) ?? fallback);
        var mid = Cookie("KUGOU_API_MID", Cookie("mid"));
        var dfid = Cookie("dfid", "-");
        var user = Cookie("userid", "0");
        var token = Cookie("token");
        var request = new KugouRequest { BaseUri = new Uri("https://gateway.kugou.com"), Method = HttpMethod.Post, ClearDefaultParams = true };
        Copy(D(("area_code", "1"), ("mid", mid), ("userid", user), ("uuid", "-"), ("platform", "android"),
            ("token", token), ("dfid", dfid), ("appid", "3116"), ("clientver", "11621"), ("clienttime", now.ToString())), request.Params);
        if (id == 3104)
        {
            request.Path = "/youth/api/channel/v3/get_featured_channel";
            request.Params["bi_index"] = Text("bi_index", "0");
            request.Params["label"] = Text("label");
            request.Body = D(("uuid", "-"), ("platform", "android"), ("clientver", 11621), ("dfid", dfid),
                ("clienttime", now), ("vip_flags", 3), ("action", "login"), ("userid", long.TryParse(user, out var u) ? u : 0),
                ("vip_type", 6), ("playlist_ver", 2), ("area_code", "1"), ("u_info", Text("u_info")),
                ("appid", "3116"), ("mid", mid), ("m_type", 1));
        }
        else if (id is 3105 or 3106)
        {
            request.Path = id == 3105 ? "/youth/v1/song/longaudio_recommend" : "/youth/v1/song/lab_feature_list";
            request.Params["module_id"] = "1";
            request.Params["card_id"] = "3105";
            if (id == 3106) request.Method = HttpMethod.Get;
            else
            {
                object history = Array.Empty<object>();
                if (values.TryGetValue("album_playlist", out var value) && value is not null)
                {
                    try
                    {
                        using var json = JsonDocument.Parse(value is string text ? text : KugouCrypto.ToJson(value));
                        if (json.RootElement.ValueKind == JsonValueKind.Array) history = json.RootElement.Clone();
                    }
                    catch (JsonException) { }
                }
                request.Body = D(("album_playlist", history));
            }
        }
        else if (id == 3107)
        {
            request.Path = "/concepts/v1/ai/recommend_song";
            var size = ReadIntValue(values, "pagesize", 6);
            var page = ReadIntValue(values, "page", 1);
            request.Body = D(("page", page == 0 ? 1 : page), ("pagesize", size == 0 ? 6 : size), ("source", 1));
        }
        else
        {
            request.Path = id == 3103 ? "/youth/v1/song/tag_card_recommend" : "/youth/v1/song/single_card_recommend";
            request.Params["ver"] = "v2";
            request.Params["module_id"] = "1";
            if (id != 3103)
            {
                request.Params["card_id"] = id.ToString();
                var size = ReadIntValue(values, "pagesize", id is 3004 or 3006 ? 10 : 30);
                request.Params["pagesize"] = (size == 0 ? (id is 3004 or 3006 ? 10 : 30) : size).ToString();
            }
            request.Body = D(("source_mixsong", Text("source_mixsong")), ("tagid", Text("tagid")), ("u_info", Text("u_info")));
        }
        request.Headers["User-Agent"] = "Android16-1070-11621-130-0-DiscoveryCard-wifi";
        if (request.Body is not null) request.Headers["Content-Type"] = "application/json; charset=utf-8";
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        return request;
    }
}
