using System.Text;
using System.Text.Json.Nodes;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private static bool UsesImageUploadRoute(string route) => route.Equals("/playlist/pic/upload", StringComparison.OrdinalIgnoreCase) ||
        route.Equals("/user/update/avatar", StringComparison.OrdinalIgnoreCase);

    private async Task<KugouResponse> InvokeImageUploadRouteAsync(string route, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var avatar = route.Equals("/user/update/avatar", StringComparison.OrdinalIgnoreCase);
        object? imageInput = null;
        foreach (var name in avatar ? new[] { "imgFile", "img", "file" } : new[] { "data", "file" })
            if (values.TryGetValue(name, out imageInput) && imageInput is not null) break;
        byte[] image;
        if (imageInput is byte[] bytes) image = bytes;
        else if (avatar && imageInput is string encoded)
        {
            if (encoded.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var separator = encoded.IndexOf(',');
                if (separator < 0) throw new ArgumentException("Invalid image data URL.", nameof(values));
                encoded = encoded[(separator + 1)..];
            }
            try { image = Convert.FromBase64String(encoded); }
            catch (FormatException exception) { throw new ArgumentException("Invalid base64 image.", nameof(values), exception); }
        }
        else if (!avatar && imageInput is string filename)
        {
            var info = new FileInfo(filename);
            if (!info.Exists || info.Length is <= 0 or > 10485760 ||
                !new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" }.Contains(info.Extension, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Invalid image file.", nameof(values));
            var root = Environment.GetEnvironmentVariable("KUGOU_API_UPLOAD_FILE_ROOT");
            if (!string.IsNullOrEmpty(root))
            {
                var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!info.FullName.StartsWith(fullRoot, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    throw new ArgumentException("Image file is outside the configured upload directory.", nameof(values));
                FileSystemInfo? current = info;
                while (current is not null && current.FullName.Length >= fullRoot.Length - 1)
                {
                    if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new ArgumentException("Image paths containing links are not allowed with a configured upload directory.", nameof(values));
                    current = current is FileInfo file ? file.Directory : ((DirectoryInfo)current).Parent;
                }
            }
            image = await File.ReadAllBytesAsync(info.FullName, cancellationToken).ConfigureAwait(false);
        }
        else throw new ArgumentException("Image data is required.", nameof(values));
        if (image.Length is < 12 or > 10485760 ||
            !(image.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47 }) ||
              image.AsSpan().StartsWith(new byte[] { 0xff, 0xd8, 0xff }) ||
              image.AsSpan().StartsWith("GIF8"u8) || image.AsSpan().StartsWith("BM"u8) ||
              image.AsSpan().StartsWith("RIFF"u8) && image.AsSpan(8, 4).SequenceEqual("WEBP"u8)))
            throw new ArgumentException("Image format or size is invalid.", nameof(values));
        var date = DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        var checksum = KugouCrypto.Md5Hex(date + "hewry678WEK23D");
        var request = new KugouRequest
        {
            BaseUri = new Uri("http://imgphp.kugou.com"), Method = HttpMethod.Post,
            ClearDefaultParams = true, ClearDefaultHeaders = true, NotSignature = true
        };
        if (!avatar)
        {
            request.Path = "/imageupload/stream.php";
            Copy(D(("type", ReadTextValue(values, "type") ?? "custom"),
                ("extendName", ReadTextValue(values, "extendName") ?? ".jpg"),
                ("md5", ReadTextValue(values, "md5") ?? checksum), ("jsonResponse", 1)), request.Params);
            request.Body = image;
            request.Headers["Content-Type"] = "application/octet-stream";
        }
        else
        {
            request.Path = "/imageupload/post.php";
            using var multipart = new MultipartFormDataContent();
            multipart.Add(new StringContent("kugouicon", Encoding.UTF8), "type");
            multipart.Add(new StringContent(checksum, Encoding.UTF8), "md5");
            multipart.Add(new ByteArrayContent(image), "file", ReadTextValue(values, "filename") ?? "avatar.jpg");
            request.Body = await multipart.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            request.Headers["Content-Type"] = multipart.Headers.ContentType!.ToString();
        }
        var result = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        var response = JsonNode.Parse(result.BodyText) as JsonObject ?? throw new InvalidDataException("Invalid image upload response.");
        if (response["IsSuccess"]?.GetValue<bool>() != true)
            throw new InvalidDataException("Image upload was rejected: " + (response["Message"]?.ToJsonString() ?? "unknown error"));
        if (!avatar)
            return result.WithBodyText(new JsonObject { ["status"] = 1, ["FileName"] = response["FileName"]?.DeepClone() }.ToJsonString());
        var uploadedName = (response["FileName"] as JsonArray)?.FirstOrDefault()?.GetValue<string>();
        if (string.IsNullOrEmpty(uploadedName)) throw new InvalidDataException("Image upload returned no filename.");
        var updateValues = new Dictionary<string, object?>(values, StringComparer.Ordinal) { ["photo"] = uploadedName };
        var update = await InvokeExtendedUserRouteAsync("/user/update", updateValues, cancellationToken).ConfigureAwait(false);
        var updatedJson = JsonNode.Parse(update.BodyText) as JsonObject ?? throw new InvalidDataException("Invalid profile update response.");
        updatedJson["photo"] = uploadedName;
        updatedJson["pic"] = "http://c1.kgimg.com/v2/kugouicon/" + uploadedName;
        return update.WithBodyText(updatedJson.ToJsonString());
    }
}
