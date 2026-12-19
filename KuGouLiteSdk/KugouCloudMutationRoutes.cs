using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesCloudMutationRoute(string route) => route.ToLowerInvariant() is
        "/playlist/del" or "/playlist/pic" or "/playlist/sort" or "/playlist/tracks/sort" or "/playlist/update";

    private async Task<KugouResponse> InvokeCloudMutationRouteAsync(
        string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var normalizedRoute = route.ToLowerInvariant();
        if (normalizedRoute == "/playlist/del")
            return await InvokePlaylistDeleteRouteAsync(values, cancellationToken).ConfigureAwait(false);

        var body = D();
        if (normalizedRoute == "/playlist/update")
        {
            body["total_ver"] = ReadLongValue(values, "total_ver", 0);
            body["listid"] = ReadLongValue(values, "listid", 0);
            body["type"] = ReadIntValue(values, "type", 0);
            body["sort"] = ReadIntValue(values, "sort", 0);
            body["tags"] = ReadTextValue(values, "tags") ?? string.Empty;
            body["intro"] = ReadTextValue(values, "intro") ?? string.Empty;
            foreach (var name in new[] { "name", "pic" })
            {
                var value = ReadTextValue(values, name);
                if (!string.IsNullOrEmpty(value)) body[name] = value;
            }
        }
        else
        {
            var input = ReadTextValue(values, "data");
            if (string.IsNullOrWhiteSpace(input))
                throw new ArgumentException("At least one sorting or cover item is required.", nameof(values));
            var items = new List<Dictionary<string, object?>>();
            foreach (var entry in input.Split(','))
            {
                var parts = entry.Split('|');
                var expected = normalizedRoute == "/playlist/tracks/sort" ? 2 : 3;
                if (parts.Length != expected || !long.TryParse(parts[0], out var id) || id <= 0 ||
                    !int.TryParse(parts[1], out var number))
                    throw new ArgumentException("Invalid sorting or cover item.", nameof(values));
                if (normalizedRoute == "/playlist/tracks/sort")
                    items.Add(D(("fileid", id), ("sort", number)));
                else if (normalizedRoute == "/playlist/sort")
                {
                    if (!int.TryParse(parts[2], out var sort))
                        throw new ArgumentException("Invalid playlist sort value.", nameof(values));
                    items.Add(D(("listid", id), ("type", number), ("sort", sort)));
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(parts[2]))
                        throw new ArgumentException("A playlist cover is required.", nameof(values));
                    var cover = parts[2].StartsWith("stdmusic/", StringComparison.Ordinal)
                        ? parts[2] : "stdmusic/" + parts[2].Split('/')[^1];
                    items.Add(D(("listid", id), ("type", number), ("pic", cover)));
                }
            }
            if (normalizedRoute == "/playlist/tracks/sort")
            {
                body["listid"] = ReadLongValue(values, "listid", 0);
                body["list_ver"] = ReadLongValue(values, "list_ver", 0);
                body["type"] = ReadIntValue(values, "type", 0);
            }
            else body["total_ver"] = ReadLongValue(values, "total_ver", 0);
            body["data"] = items;
        }

        var cookies = CookieStore.Merge();
        foreach (var item in ExtractPrefixed(values, "cookie:"))
            cookies[item.Key] = KugouCrypto.FormatValueForQuery(item.Value);
        var mid = cookies.GetValueOrDefault("KUGOU_API_MID") ?? cookies.GetValueOrDefault("mid") ?? string.Empty;
        var dfid = cookies.GetValueOrDefault("dfid") ?? "-";
        var userId = cookies.GetValueOrDefault("userid") ?? "0";
        var token = cookies.GetValueOrDefault("token") ?? string.Empty;
        var aesToken = KugouCrypto.RandomString(6);
        var aesHash = KugouCrypto.Md5Hex(aesToken);
        var key = aesHash[..16];
        var iv = aesHash[16..];
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get(route).Upstream,
            Method = HttpMethod.Post,
            Body = Convert.FromHexString(KugouCrypto.AesEncryptHex(body, key, iv)),
            ClearDefaultParams = true,
            NotSignature = true
        };
        request.Params["appid"] = KugouConstants.LiteAppId;
        request.Params["clientver"] = KugouConstants.LiteClientVersion;
        request.Params["mid"] = mid;
        request.Params["clienttime"] = now;
        request.Params["key"] = KugouCrypto.SignParamsKey(now);
        request.Params["dfid"] = dfid;
        request.Params["p"] = KugouCrypto.RsaPkcs1EncryptHex(D(("aes", aesToken), ("uid", userId), ("token", token))).ToUpperInvariant();
        request.Headers["x-router"] = "cloudlist.service.kugou.com";
        request.Headers["Content-Type"] = "application/json;charset=utf-8";
        foreach (var cookie in cookies) request.Cookies[cookie.Key] = cookie.Value;

        var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        using (var json = response.TryParseJson())
            if (json is not null) return response;
        try
        {
            var plaintext = KugouCrypto.AesDecryptHex(Convert.ToHexString(response.RawBody), key, iv);
            using var json = JsonDocument.Parse(plaintext);
            return response.WithBodyText(plaintext);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or DecoderFallbackException)
        {
            throw new InvalidDataException("Unable to decode the cloud playlist response.", exception);
        }
    }

    private Task<KugouResponse> InvokePlaylistDeleteRouteAsync(
        Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var listId = ReadLongValue(values, "listid", 0);
        if (listId <= 0)
            throw new ArgumentOutOfRangeException(nameof(values), "A positive playlist ID is required.");

        var cookies = CookieStore.Merge();
        foreach (var item in ExtractPrefixed(values, "cookie:"))
            cookies[item.Key] = KugouCrypto.FormatValueForQuery(item.Value);

        var userId = ReadTextValue(values, "userid") ?? cookies.GetValueOrDefault("userid") ?? "0";
        if (!long.TryParse(userId, out var userIdValue) || userIdValue < 0)
            throw new ArgumentException("A numeric user ID is required.", nameof(values));
        var token = ReadTextValue(values, "token") ?? cookies.GetValueOrDefault("token") ?? string.Empty;
        var request = new KugouRequest
        {
            Path = KugouApiCatalog.Get("/playlist/del").Upstream,
            Method = HttpMethod.Post,
            Body = D(
                ("userid", userIdValue),
                ("token", token),
                ("listid", listId),
                ("total_ver", 0),
                ("type", ReadIntValue(values, "type", 0))),
            IncludeCookieHeader = true
        };
        foreach (var cookie in cookies)
            request.Cookies[cookie.Key] = cookie.Value;
        return SendAsync(request, cancellationToken);
    }
}
