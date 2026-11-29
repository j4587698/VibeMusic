using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private sealed record ListenSession(string Cookie, string ClientTime, string ServerString, string Field2);
    private sealed record CachedListenSession(DateTimeOffset Expires, Task<ListenSession> Pending);
    private readonly Dictionary<string, CachedListenSession> _listenSessions = new(StringComparer.Ordinal);
    private readonly object _listenSessionsLock = new();

    private async Task<KugouResponse> InvokeListenReportAsync(Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        string Text(string name, string fallback = "") => ReadTextValue(values, name) is { Length: > 0 } value ? value : fallback;
        string Cookie(string name, string fallback = "") => Text("cookie:" + name, CookieStore.Get(name) ?? fallback);
        static bool Clean(string value) => value.Length > 0 && value.IndexOfAny(['&', '\t', '\r', '\n']) < 0;
        static bool Unsigned(string value, out long number)
        {
            number = 0;
            return Regex.IsMatch(value, "^(0|[1-9][0-9]*)$") &&
                long.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number) &&
                number <= 9007199254740991L;
        }
        var uuid = Text("uuid", Cookie("uuid", Cookie("KUGOU_API_GUID"))).Replace("-", "");
        var mid = Text("mid", Cookie("mid", Cookie("KUGOU_API_MID")));
        var userid = Text("userid", Cookie("userid"));
        var token = Text("token", Cookie("token"));
        var song = Text("mixsongid");
        var kind = Text("event");
        var state = Text("state", "完整播放");
        var device = Text("device_model", Text("dev", Cookie("KUGOU_API_DEV", "KuGouMusicApi")));
        var system = Text("system_version", "9");
        var width = Text("screen_width", "1920");
        var height = Text("screen_height", "1080");
        var ip = Text("local_ip", "0.0.0.0");
        var sync = values.ContainsKey("d_sec") || values.ContainsKey("diff_sec");
        if (!Regex.IsMatch(uuid, "^[a-zA-Z0-9]{32}$") || !Clean(mid) || !Unsigned(userid, out var uid) || uid == 0 || token.Length == 0 ||
            !Unsigned(song, out var songId) || songId == 0 || kind is not ("start" or "end"))
            throw new ArgumentException("Valid account, device, song and playback event are required.", nameof(values));
        if (!Clean(device) || device.Length > 128 || device.Any(char.IsControl) ||
            !Regex.IsMatch(system, @"^\d+(?:\.\d+)*$") || system.Length > 16 ||
            !Unsigned(width, out var screenWidth) || screenWidth is < 1 or > 65535 ||
            !Unsigned(height, out var screenHeight) || screenHeight is < 1 or > 65535 || !IPAddress.TryParse(ip, out _))
            throw new ArgumentException("Invalid playback reporting device parameters.", nameof(values));
        var duration = 0L;
        if (kind == "end" && (!Unsigned(Text("duration"), out duration) || !Clean(state)))
            throw new ArgumentException("End events require a valid playback duration and state.", nameof(values));
        if (sync && (kind != "end" || !Unsigned(Text("d_sec"), out _) || !Unsigned(Text("diff_sec"), out var delta) ||
            delta > (duration + 999) / 1000))
            throw new ArgumentException("Invalid listening grade synchronization values.", nameof(values));

        async Task<KugouResponse> Request(string path, HttpMethod method, Dictionary<string, object?> query, object? body, string action)
        {
            var request = new KugouRequest
            {
                BaseUri = new Uri("http://d.kugou.com"), Path = path, Method = method, Body = body,
                ClearDefaultParams = true, ClearDefaultHeaders = true, NotSignature = true
            };
            Copy(query, request.Params);
            if (method == HttpMethod.Post) request.Headers["Content-Type"] = "application/octet-stream";
            if (path != "/v3/qrydid")
            {
                request.Headers["KG-Rec"] = "1";
                request.Headers["User-Agent"] = $"Android{system}-1070-10597-18-0-Cscc{action}-wifi";
            }
            var result = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            using var json = result.TryParseJson();
            if (!result.IsSuccessStatusCode || json is null || json.RootElement.ValueKind != JsonValueKind.Object ||
                TryReadInt32(json.RootElement, "status") == 0 ||
                (TryReadInt32(json.RootElement, "errcode") is { } err && err != 0) ||
                (TryReadInt32(json.RootElement, "error_code") is { } error && error != 0))
                throw new InvalidDataException($"Playback report failed at {path} (HTTP {result.StatusCodeNumber}).");
            return result;
        }
        async Task<ListenSession> CreateSession()
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var data = KugouCrypto.ToJson(D(("machine", device), ("mid", mid), ("uuid", uuid), ("wh", new[] { screenWidth, screenHeight })));
            var deviceResult = await Request("/v3/qrydid", HttpMethod.Post,
                D(("appid", "and02"), ("_t", timestamp), ("sign", KugouCrypto.Md5Hex($"_t{timestamp}appidand02pbKC7zn{{4U*ydo2M1Rir{data}"))), data, "Gen").ConfigureAwait(false);
            using var deviceJson = deviceResult.TryParseJson();
            if (deviceJson is null || !deviceJson.RootElement.TryGetProperty("data", out var deviceData) ||
                TryReadString(deviceData, "deviceid") is not { Length: > 0 } deviceId)
                throw new InvalidDataException("Playback service did not return a device ID.");
            var field2 = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(KugouConstants.PublicLiteRsaKey);
            var encrypted = Convert.ToBase64String(rsa.Encrypt(Encoding.UTF8.GetBytes($"{uuid}\t{field2}\t{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}\t{deviceId}"), RSAEncryptionPadding.Pkcs1));
            timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var sessionResult = await Request("/v2/gen", HttpMethod.Get,
                D(("s", encrypted), ("appid", "3116"), ("_t", timestamp),
                    ("sign", KugouCrypto.Md5Hex($"_t{timestamp}appid3116s{encrypted}{KugouConstants.AndroidSignatureSalt}"))), null, "Gen").ConfigureAwait(false);
            using var sessionJson = sessionResult.TryParseJson();
            if (sessionJson is null || TryReadString(sessionJson.RootElement, "data") is not { Length: > 0 } encoded)
                throw new InvalidDataException("Playback service returned an invalid session.");
            try
            {
                using var aes = Aes.Create();
                aes.Key = Encoding.UTF8.GetBytes(field2);
                aes.IV = Encoding.UTF8.GetBytes(uuid[..16]);
                using var decryptor = aes.CreateDecryptor();
                var cipher = Convert.FromBase64String(encoded);
                using var plain = JsonDocument.Parse(decryptor.TransformFinalBlock(cipher, 0, cipher.Length));
                var cookie = TryReadString(plain.RootElement, "cookie");
                var clienttime = TryReadString(plain.RootElement, "clienttime");
                var server = TryReadString(plain.RootElement, "serverstr");
                if (string.IsNullOrEmpty(cookie) || clienttime is null || string.IsNullOrEmpty(server))
                    throw new InvalidDataException("Playback service returned an incomplete session.");
                return new ListenSession(cookie, clienttime, server, field2);
            }
            catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
            { throw new InvalidDataException("Playback service returned an invalid encrypted session.", exception); }
        }
        var cacheKey = KugouCrypto.Md5Hex(KugouCrypto.ToJson(new object[] { uuid, mid, userid, token, device, system, screenWidth, screenHeight }));
        CachedListenSession session;
        lock (_listenSessionsLock)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var key in _listenSessions.Where(entry => entry.Value.Expires <= now).Select(entry => entry.Key).ToArray())
                _listenSessions.Remove(key);
            if (!_listenSessions.TryGetValue(cacheKey, out session!))
            {
                if (_listenSessions.Count >= 256) _listenSessions.Remove(_listenSessions.First().Key);
                session = new CachedListenSession(now.AddMinutes(30), CreateSession());
                _listenSessions[cacheKey] = session;
            }
        }
        KugouResponse? report = null;
        string? reportError = null;
        try
        {
            var established = await session.Pending.WaitAsync(cancellationToken).ConfigureAwait(false);
            var fields = kind == "start"
                ? new List<string> { "type_id=20431", "action=play", "fo3=3878,4320,4326,5747,5749,7229,7289,7863", "spt=0", "sty=手动", $"mixsongid={song}", "source=46", "ivar1=1", "fo=/专辑播放页" }
                : new List<string> { "type_id=4", "action=play", "fo3=3878,4320,4326,5747,5749,7229,7289,7863", $"duration={duration}", "svar3=0", "svar2=0", "fo=我的音乐/主态/自建歌单/RU", "sty=手动", $"state={state}", $"mixsongid={song}", "source=46", "ivar3=0", "type=1", "fs=1.0", "ivar1=1" };
            fields.AddRange(new[] { $"mid={mid}", $"uuid={uuid}", "ss1=1", "ss2=1", $"sys={system}", $"mod={device}", "channelid=18",
                $"ip={ip}", "net=1", "ver=10597", "gitversion=7aa8a76", $"time={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                $"userid={userid}", $"ss3={KugouCrypto.Md5Hex(Guid.NewGuid().ToString())}" });
            static byte[] Deflate(byte[] bytes)
            {
                using var stream = new MemoryStream();
                using (var zlib = new ZLibStream(stream, CompressionLevel.Optimal, true)) zlib.Write(bytes);
                return stream.ToArray();
            }
            var eventBytes = Encoding.UTF8.GetBytes(string.Join("&", fields));
            var line1 = string.Join("\t", new[] { "4", "1", uuid, "0", "3116", "10597", "18", system, device, uuid, mid, "0", "000000000000000000000000000000000000" });
            var line2 = string.Join("\t", new[] { eventBytes.Length.ToString(), "10048", "0", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), "1", userid, "0", "0" });
            var prefix = Encoding.UTF8.GetBytes($"{line1}\r\n{line2}\r\n");
            var compressed = Deflate(eventBytes);
            var plain = new byte[prefix.Length + compressed.Length];
            prefix.CopyTo(plain, 0);
            compressed.CopyTo(plain, prefix.Length);
            using var aes = Aes.Create();
            aes.Key = Encoding.UTF8.GetBytes(KugouCrypto.Md5Hex(uuid + established.ClientTime + established.Field2 + established.ServerString));
            aes.IV = Encoding.UTF8.GetBytes(uuid[..16]);
            using var encryptor = aes.CreateEncryptor();
            var deflated = Deflate(plain);
            var encrypted = encryptor.TransformFinalBlock(deflated, 0, deflated.Length);
            var query = D(("cookie", established.Cookie), ("length", plain.Length.ToString()), ("appid", "3116"),
                ("_t", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()));
            var signText = string.Concat(query.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => entry.Key + entry.Value)) + KugouConstants.AndroidSignatureSalt;
            var signBytes = Encoding.UTF8.GetBytes(signText).Concat(encrypted).ToArray();
            query["sign"] = KugouCrypto.Md5Hex(signBytes);
            report = await Request("/v2/post", HttpMethod.Post, query, encrypted, "Post").ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or CryptographicException or FormatException)
        {
            lock (_listenSessionsLock)
                if (_listenSessions.TryGetValue(cacheKey, out var current) && ReferenceEquals(current, session)) _listenSessions.Remove(cacheKey);
            if (!sync) throw;
            reportError = exception.Message;
        }
        catch (OperationCanceledException)
        {
            if (session.Pending.IsCanceled)
                lock (_listenSessionsLock)
                    if (_listenSessions.TryGetValue(cacheKey, out var current) && ReferenceEquals(current, session)) _listenSessions.Remove(cacheKey);
            throw;
        }
        if (!sync) return report!;
        KugouResponse? grade = null;
        string? gradeError = null;
        try
        {
            var gradeValues = new Dictionary<string, object?>(values, StringComparer.Ordinal) { ["uuid"] = uuid, ["mid"] = mid, ["userid"] = userid, ["token"] = token };
            grade = await InvokeExtendedUserRouteAsync("/user/grade/info", gradeValues, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or CryptographicException)
        { gradeError = exception.Message; }
        using var gradeJson = grade?.TryParseJson();
        var gradeAccepted = grade is { IsSuccessStatusCode: true } && gradeJson is not null && gradeJson.RootElement.ValueKind == JsonValueKind.Object &&
            TryReadInt32(gradeJson.RootElement, "status") != 0 && (TryReadInt32(gradeJson.RootElement, "error_code") ?? TryReadInt32(gradeJson.RootElement, "errcode") ?? 0) == 0;
        var resultBody = D(("status", report is not null || gradeAccepted ? 1 : 0), ("data", D(
            ("report", report is null ? D(("status", 0), ("msg", reportError)) : JsonNode.Parse(report.BodyText)),
            ("grade", gradeJson is null ? D(("status", 0), ("msg", gradeError)) : JsonNode.Parse(grade!.BodyText)),
            ("playback_accepted", report is not null), ("grade_synced", gradeAccepted))));
        return new KugouResponse(report is not null || gradeAccepted ? HttpStatusCode.OK : HttpStatusCode.BadGateway,
            Encoding.UTF8.GetBytes(KugouCrypto.ToJson(resultBody)), Array.Empty<string>(), new Dictionary<string, string>());
    }
}
