using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesCloudFileRoute(string route) => route.Equals("/user/cloud/del", StringComparison.OrdinalIgnoreCase) ||
        route.Equals("/user/cloud/match", StringComparison.OrdinalIgnoreCase) || route.Equals("/user/cloud/upload", StringComparison.OrdinalIgnoreCase);

    private async Task<KugouResponse> InvokeCloudFileRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        if (route.Equals("/user/cloud/upload", StringComparison.OrdinalIgnoreCase))
            return await InvokeCloudUploadAsync(values, cancellationToken).ConfigureAwait(false);
        string? Value(string name) => ReadTextValue(values, name);
        string? Cookie(string name) => Value("cookie:" + name) ?? CookieStore.Get(name);
        string? First(params string[] names) => names.Select(Value).FirstOrDefault(value => !string.IsNullOrEmpty(value));
        List<string> ListValues(params string[] names)
        {
            object? raw = null;
            foreach (var name in names)
                if (values.TryGetValue(name, out raw) && raw is not null && raw.ToString() != "") break;
            if (raw is null) return [];
            var rawText = raw is string text ? text : KugouCrypto.ToJson(raw);
            if (rawText.TrimStart().StartsWith('['))
            {
                try
                {
                    using var json = JsonDocument.Parse(rawText);
                    if (json.RootElement.ValueKind == JsonValueKind.Array)
                        return json.RootElement.EnumerateArray().Select(e => e.ToString().Trim()).Where(s => s.Length > 0).ToList();
                }
                catch (JsonException) { }
            }
            return rawText.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }
        var appid = ReadIntValue(values, "appid", KugouConstants.LiteAppId);
        var clientver = ReadIntValue(values, "clientver", KugouConstants.LiteClientVersion);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var mid = Cookie("KUGOU_API_MID") ?? Value("mid") ?? "";
        var user = Value("userid") ?? Cookie("userid") ?? "0";
        var token = Value("token") ?? Cookie("token") ?? "";
        var albumIds = ListValues("album_audio_ids", "album_audio_id", "mixid", "mix_id");
        var request = new KugouRequest { Method = HttpMethod.Post, ClearDefaultParams = true, NotSignature = true };
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        if (route.Equals("/user/cloud/match", StringComparison.OrdinalIgnoreCase))
        {
            var hashes = ListValues("hash", "filename");
            if (hashes.Count == 0 && values.TryGetValue("data", out var data) && data is byte[] bytes && bytes.Length > 0)
                hashes.Add(KugouCrypto.Md5Hex(bytes));
            if (hashes.Count == 0) throw new ArgumentException("A hash or file data is required.", nameof(values));
            var items = hashes.Select((hash, index) =>
            {
                var item = D(("hash", hash.ToLowerInvariant()));
                var album = index < albumIds.Count ? albumIds[index] : albumIds.FirstOrDefault();
                if (long.TryParse(album, out var albumId) && albumId > 0) item["album_audio_id"] = album;
                return item;
            }).ToArray();
            request.BaseUri = new Uri("http://kmr.service.kugou.com");
            request.Path = "/v2/album_audio/audio";
            request.Body = D(("appid", appid), ("clienttime", now), ("clientver", clientver), ("data", items),
                ("dfid", Cookie("dfid") ?? Value("dfid") ?? "-"), ("key", KugouCrypto.SignParamsKey(now.ToString(), appid, clientver)),
                ("mid", mid), ("show_privilege", 0), ("show_author_alias", 0), ("show_rel_album_audio_info", 0), ("show_remarks", 0));
            request.Headers["x-router"] = "kmr.service.kugou.com";
            request.Headers["Content-Type"] = "application/json";
            var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            var json = JsonNode.Parse(response.BodyText) as JsonObject;
            if (json?["status"]?.ToString() != "1" || json["data"] is not JsonArray list) return response;
            var matches = new JsonArray();
            foreach (var entry in list)
            {
                var candidate = entry is JsonArray array ? array.FirstOrDefault() as JsonObject : entry as JsonObject;
                if (candidate is null) continue;
                var audio = candidate["audio_info"] as JsonObject;
                var album = long.TryParse(candidate["album_audio_id"]?.ToString(), out var aid) ? aid : 0;
                var audioId = long.TryParse((audio?["audio_id"] ?? candidate["audio_id"])?.ToString(), out var trackId) ? trackId : 0;
                var hash = (audio?["hash"] ?? candidate["hash"])?.ToString() ?? "";
                if (album == 0 && audioId == 0 && hash.Length == 0) continue;
                matches.Add((JsonNode)new JsonObject
                {
                    ["album_audio_id"] = album,
                    ["audio_id"] = audioId,
                    ["hash_std"] = hash,
                    ["hash"] = hash,
                    ["author_name"] = candidate["author_name"]?.ToString() ?? "",
                    ["audio_name"] = (candidate["ori_audio_name"] ?? candidate["audio_name"] ?? candidate["songname"])?.ToString() ?? "",
                    ["suffix_audio_name"] = candidate["suffix_audio_name"]?.ToString() ?? "",
                    ["album_info"] = candidate["album_info"]?.DeepClone(),
                    ["raw"] = candidate.DeepClone()
                });
            }
            json["match"] = matches.FirstOrDefault()?.DeepClone();
            json["match_list"] = matches;
            return response.WithBodyText(json.ToJsonString());
        }
        var fileIds = ListValues("fileids", "fileid", "kv_ids", "kv_id");
        if (fileIds.Count == 0) throw new ArgumentException("At least one cloud file ID is required.", nameof(values));
        var files = fileIds.Select((file, index) =>
        {
            var album = index < albumIds.Count ? albumIds[index] : albumIds.FirstOrDefault() ?? First("mixid", "mix_id");
            return D(("kv_id", long.TryParse(file, out var fileId) && fileId != 0 ? (object)fileId : file),
                ("album_audio_id", long.TryParse(album, out var albumId) ? albumId : 0));
        }).ToArray();
        var aes = KugouCrypto.PlaylistAesEncrypt(D(("data", files)));
        request.BaseUri = new Uri("https://mcloudservice.kugou.com");
        request.Path = "/v1/del_files";
        request.Body = Convert.FromBase64String(aes.CipherBase64);
        Copy(D(("clienttime", now), ("mid", mid), ("key", KugouCrypto.SignParamsKey(now.ToString(), appid, clientver)),
            ("clientver", clientver), ("appid", appid),
            ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("aes", aes.Key), ("uid", user), ("token", token))).ToUpperInvariant())), request.Params);
        var result = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        using (var json = result.TryParseJson())
            if (json is not null) return result;
        try
        {
            var decoded = KugouCrypto.PlaylistAesDecrypt(Convert.ToBase64String(result.RawBody), aes.Key);
            using var json = JsonDocument.Parse(decoded);
            return result.WithBodyText(decoded);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or DecoderFallbackException)
        {
            throw new InvalidDataException("Unable to decode the cloud file response.", exception);
        }
    }

    private async Task<KugouResponse> InvokeUserCloudListAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string? Value(string name) => ReadTextValue(values, name);
        string Cookie(string name, string fallback = "") =>
            Value("cookie:" + name) ?? CookieStore.Get(name) ?? fallback;

        var user = Value("userid") ?? Cookie("userid", "0");
        var token = Value("token") ?? Cookie("token");
        var mid = Cookie("KUGOU_API_MID", Value("mid") ?? "");
        var appid = ReadIntValue(values, "appid", KugouConstants.LiteAppId);
        var clientver = ReadIntValue(values, "clientver", KugouConstants.LiteClientVersion);
        var clientTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var page = ReadIntValue(values, "page", 1);
        var pageSize = ReadIntValue(values, "pagesize", 30);
        var encrypted = KugouCrypto.PlaylistAesEncrypt(D(("page", page), ("pagesize", pageSize), ("getkmr", 1)));
        var request = new KugouRequest
        {
            BaseUri = new Uri("https://mcloudservice.kugou.com"),
            Path = "/v1/get_list",
            Method = HttpMethod.Post,
            ClearDefaultParams = true,
            NotSignature = true,
            Body = Convert.FromBase64String(encrypted.CipherBase64)
        };
        Copy(D(
            ("clienttime", clientTime),
            ("mid", mid),
            ("key", KugouCrypto.SignParamsKey(clientTime.ToString(), appid, clientver)),
            ("clientver", clientver),
            ("appid", appid),
            ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("aes", encrypted.Key), ("uid", user), ("token", token))).ToUpperInvariant())),
            request.Params);
        foreach (var cookie in ExtractPrefixed(new Dictionary<string, object?>(values, StringComparer.Ordinal), "cookie:"))
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);

        var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        using (var json = response.TryParseJson())
        {
            if (json is not null)
            {
                return response;
            }
        }

        try
        {
            var decoded = KugouCrypto.PlaylistAesDecrypt(Convert.ToBase64String(response.RawBody), encrypted.Key);
            using var json = JsonDocument.Parse(decoded);
            return response.WithBodyText(decoded);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or DecoderFallbackException)
        {
            throw new InvalidDataException("Unable to decode the cloud list response.", exception);
        }
    }

    private async Task<KugouResponse> InvokeCloudUploadAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        string Cookie(string name, string fallback = "") => Text("cookie:" + name, CookieStore.Get(name) ?? fallback);
        if (!values.TryGetValue("data", out var raw) || raw is not byte[] { Length: > 0 } file)
            throw new ArgumentException("Audio file data is required.", nameof(values));
        var user = Text("userid", Cookie("userid", "0"));
        var token = Text("token", Cookie("token"));
        var mid = Cookie("KUGOU_API_MID", Text("mid"));
        var dfid = Cookie("dfid", Text("dfid", "-"));
        var uuid = Cookie("KUGOU_API_GUID", Text("uuid", "-"));
        var appid = ReadIntValue(values, "appid", KugouConstants.LiteAppId);
        var version = ReadIntValue(values, "clientver", KugouConstants.LiteClientVersion);
        var startTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var filename = Text("filename", KugouCrypto.Md5Hex(file)).ToLowerInvariant();
        var ext = Text("extendname", "mp3").TrimStart('.');
        var autoMatch = Text("auto_match", "true").ToLowerInvariant() is not ("0" or "false" or "no");
        JsonObject? match = null;
        if (autoMatch && (Text("hash_std").Length == 0 || Text("audio_id").Length == 0 ||
            Text("album_audio_id", Text("mixid", Text("mix_id"))).Length == 0))
        {
            var input = new Dictionary<string, object?>(values, StringComparer.Ordinal) { ["hash"] = filename };
            input.Remove("data");
            var response = await InvokeCloudFileRouteAsync("/user/cloud/match", input, cancellationToken).ConfigureAwait(false);
            match = (JsonNode.Parse(response.BodyText) as JsonObject)?["match"] as JsonObject;
        }
        var hashStd = Text("hash_std", match?["hash_std"]?.ToString() ?? filename).ToLowerInvariant();
        var audioId = ReadLongValue(values, "audio_id", long.TryParse(match?["audio_id"]?.ToString(), out var aid) ? aid : 0);
        var albumId = ReadLongValue(values, "album_audio_id", ReadLongValue(values, "mixid", ReadLongValue(values, "mix_id",
            long.TryParse(match?["album_audio_id"]?.ToString(), out var album) ? album : 0)));
        var author = Text("author_name", match?["author_name"]?.ToString() ?? "");
        var track = Text("track_name", Text("songname", match?["audio_name"]?.ToString() ?? filename));
        var name = Text("name", $"{(author.Length > 0 ? author + " - " : "")}{track}.{ext}");
        Dictionary<string, object?> BaseParams() => D(("version", version), ("userid", user), ("token", token),
            ("dfid", dfid), ("mid", mid), ("uuid", uuid), ("appid", appid), ("clientver", version),
            ("clienttime", DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        async Task<KugouResponse> SendBss(string url, HttpMethod method, Dictionary<string, object?> parameters, byte[]? body = null, string? authorization = null)
        {
            var request = new KugouRequest { Path = url, Method = method, ClearDefaultParams = true, NotSignature = true, Body = body };
            Copy(parameters, request.Params);
            request.Params["signature"] = KugouCrypto.SignatureAndroidParams(request.Params, "");
            request.Headers["User-Agent"] = $"Android15-1070-{version}-201-0-wifi";
            if (authorization is not null) request.Headers["Authorization"] = authorization;
            if (body is not null) request.Headers["Content-Type"] = "application/octet-stream";
            return await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        var authParams = BaseParams();
        Copy(D(("bucket", "musicclound"), ("filename", filename), ("method", "POST"), ("loginType", token.Length > 0 && user != "0" ? 1 : 0),
            ("buVerifyCode", KugouCrypto.Md5Hex($"{appid}musicclound8ae10344e9738dcb")), ("extranet", 1)), authParams);
        var authorizationResult = await SendBss("https://gateway.kugou.com/bsstrackercdngz/v1/upload/auth", HttpMethod.Get, authParams).ConfigureAwait(false);
        using var authorizationJson = authorizationResult.TryParseJson();
        if (authorizationJson is null || !authorizationJson.RootElement.TryGetProperty("data", out var authData) ||
            TryReadString(authData, "authorization") is not { Length: > 0 } authorization)
            throw new InvalidDataException("Cloud upload authorization failed.");
        var initParams = BaseParams();
        Copy(D(("bucket", "musicclound"), ("filename", filename), ("ssl", 1), ("extendname", ext), ("authorization", authorization)), initParams);
        var init = await SendBss("http://bssulbig.kugou.com/v2/multipart/initiate/music", HttpMethod.Post, initParams, authorization: authorization).ConfigureAwait(false);
        using var initJson = init.TryParseJson();
        if (initJson is null || !initJson.RootElement.TryGetProperty("data", out var initData) || initData.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Cloud upload initialization failed.");
        var uploadId = TryReadString(initData, "upload_id") ?? "";
        var host = TryReadString(initData, "external_host") ?? "";
        var fileHash = TryReadString(initData, "x-bss-filename") ?? filename;
        if (uploadId.Length > 0)
        {
            var hostUrl = host.Contains("://", StringComparison.Ordinal) ? host : "http://" + host;
            if (!Uri.TryCreate(hostUrl, UriKind.Absolute, out var hostUri) || hostUri.Scheme is not ("http" or "https") ||
                !(hostUri.Host.Equals("kugou.com", StringComparison.OrdinalIgnoreCase) || hostUri.Host.EndsWith(".kugou.com", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Cloud upload returned an invalid upload host.");
            var count = (file.Length + 1048575) / 1048576;
            for (var index = 0; index < count; index++)
            {
                var partParams = BaseParams();
                Copy(D(("bucket", "musicclound"), ("authorization", authorization), ("filename", filename),
                    ("partnumber", index + 1), ("upload_id", uploadId), ("body_empty", 1)), partParams);
                var offset = index * 1048576;
                var part = file.AsSpan(offset, Math.Min(1048576, file.Length - offset)).ToArray();
                var uploaded = await SendBss(new Uri(hostUri, "/v3/multipart/upload").AbsoluteUri, HttpMethod.Post, partParams, part, authorization).ConfigureAwait(false);
                using var uploadedJson = uploaded.TryParseJson();
                if (uploadedJson is null || TryReadInt32(uploadedJson.RootElement, "status") != 1)
                    throw new InvalidDataException("Cloud upload part was rejected.");
            }
            var completeParams = BaseParams();
            Copy(D(("bucket", "musicclound"), ("authorization", authorization), ("filename", filename),
                ("partnumber", count), ("upload_id", uploadId), ("md5", filename), ("if_id3", 1)), completeParams);
            var complete = await SendBss(new Uri(hostUri, "/v3/multipart/complete").AbsoluteUri, HttpMethod.Post, completeParams, authorization: authorization).ConfigureAwait(false);
            using var completeJson = complete.TryParseJson();
            if (completeJson is null || TryReadInt32(completeJson.RootElement, "status") != 1)
                throw new InvalidDataException("Cloud upload completion failed.");
            if (completeJson.RootElement.TryGetProperty("data", out var completeData))
                fileHash = TryReadString(completeData, "x-bss-filename") ?? fileHash;
        }
        else if (string.IsNullOrEmpty(TryReadString(initData, "x-bss-hash")))
            throw new InvalidDataException("Cloud upload initialization returned neither an upload ID nor an existing file hash.");
        var encrypted = KugouCrypto.PlaylistAesEncrypt(D(("data", new[] { D(("name", name), ("ext", ext), ("author_name", author),
                ("hash", fileHash), ("hash_std", hashStd), ("audio_id", audioId), ("bitrate", ReadIntValue(values, "bitrate", 4)),
                ("album_audio_id", albumId), ("size", file.Length), ("timelen", ReadIntValue(values, "timelen", 0))) }),
            ("list_ver", ReadLongValue(values, "list_ver", 0))));
        var add = new KugouRequest
        {
            BaseUri = new Uri("https://mcloudservice.kugou.com"),
            Path = "/v1/add_files",
            Method = HttpMethod.Post,
            ClearDefaultParams = true,
            NotSignature = true,
            Body = Convert.FromBase64String(encrypted.CipherBase64)
        };
        Copy(D(("clienttime", startTime), ("mid", mid), ("key", KugouCrypto.SignParamsKey(startTime.ToString(), appid, version)),
            ("clientver", version), ("appid", appid),
            ("p", KugouCrypto.RsaPkcs1EncryptHex(D(("aes", encrypted.Key), ("uid", user), ("token", token))).ToUpperInvariant())), add.Params);
        var result = await SendAsync(add, cancellationToken).ConfigureAwait(false);
        JsonObject? json;
        using (var parsed = result.TryParseJson())
        {
            if (parsed is not null) json = JsonNode.Parse(result.BodyText) as JsonObject;
            else
            {
                try { json = JsonNode.Parse(KugouCrypto.PlaylistAesDecrypt(Convert.ToBase64String(result.RawBody), encrypted.Key)) as JsonObject; }
                catch (Exception exception) when (exception is CryptographicException or JsonException or DecoderFallbackException)
                { throw new InvalidDataException("Unable to decode cloud upload response.", exception); }
            }
            if (json is null) throw new InvalidDataException("Invalid cloud upload response.");
            json["uploadInfo"] = new JsonObject
            {
                ["authorization"] = authorization,
                ["external_host"] = host,
                ["upload_id"] = uploadId,
                ["hash"] = fileHash,
                ["local_hash"] = filename,
                ["hash_std"] = hashStd,
                ["audio_id"] = audioId,
                ["album_audio_id"] = albumId,
                ["matched"] = match is not null,
                ["filesize"] = file.Length
            };
            return result.WithBodyText(json.ToJsonString());
        }
    }
}
