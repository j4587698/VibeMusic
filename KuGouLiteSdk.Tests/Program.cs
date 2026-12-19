using System.Net;
using System.Text.Json;
using KuGou.Lite;

var handler = new CaptureHandler();
using var http = new HttpClient(handler);
using var client = new KugouLiteClient(new KugouLiteOptions { DeviceId = "TESTDEVICE", Dfid = "123456789012345678901234" }, http);

await client.SearchAsync("test", page: 2, pageSize: 7);
var song = handler.Last;
Check(song.Uri.AbsolutePath == "/v2/search/song" && song.Router == "complexsearch.kugou.com", "song route");
Check(song.Query["page"] == "2" && song.Query["pagesize"] == "7" && song.Query["clientver"] == "201", "song pagination and version");
Check(song.Query["privilegefilter"] == "0" && song.Query["dopicfull"] == "1" && !song.Query.ContainsKey("albumhide"), "song parameters");

await client.InvokeRouteAsync("/search", new Dictionary<string, object?> { ["type"] = "invalid", ["keywords"] = "test", ["iscorrection"] = 0 });
Check(handler.Last.Uri.AbsolutePath == "/v2/search/song" && handler.Last.Query["iscorrection"] == "0", "unknown search type and explicit zero");
await client.InvokeRouteAsync("/search", new Dictionary<string, object?> { ["type"] = "album", ["sorttype"] = 2, ["searchsong"] = 1 });
Check(handler.Last.Uri.AbsolutePath == "/v1/search/album" && handler.Last.Query["pagesize"] == "20" && handler.Last.Query["sorttype"] == "0" && handler.Last.Query["searchsong"] == "1", "album defaults");
await client.SearchAsync("test", KugouSearchType.Special);
Check(handler.Last.Uri.AbsolutePath == "/v1/search/special" && handler.Last.Query["albumhide"] == "0", "other search type");

handler.Responses.Enqueue("{\"status\":1,\"data\":[[{\"album_audio_id\":\"123\",\"hash\":\"mv-hash\",\"mv_name\":\"Test MV\"}],[]]}");
var songMvs = await client.GetSongMvsTypedAsync([123, 456, 123]);
using (var body = JsonDocument.Parse(handler.Last.Body))
{
    var data = body.RootElement.GetProperty("data");
    Check(handler.Last.Method == HttpMethod.Post && handler.Last.Uri.AbsolutePath == "/kmr/v1/audio/mv" &&
        handler.Last.Router == "openapi.kugou.com" && handler.Last.KgTid == "255" &&
        data.GetArrayLength() == 2 && data[0].GetProperty("album_audio_id").GetString() == "123" &&
        data[1].GetProperty("album_audio_id").GetString() == "456" &&
        body.RootElement.GetProperty("fields").GetString() == "mkv,tags" &&
        songMvs.Items.Count == 1 && songMvs.Items[0].Hash == "mv-hash" &&
        songMvs.Items[0].AlbumAudioId == "123", "song MV batch request and mapping");
}

await client.InvokeRouteDtoAsync("/kmr/audio/mv", KugouRouteRequestDto.FromParameters(
    ("album_audio_id", "123,456"), ("fields", "mkv,tags")));
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("data").GetArrayLength() == 2 &&
        body.RootElement.GetProperty("fields").GetString() == "mkv,tags", "song MV DTO request");

await client.GetArtistAlbumsTypedAsync(123, page: 2, pageSize: 7, sort: "hot");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Method == HttpMethod.Post && handler.Last.Uri.Host == "openapi.kugou.com" &&
        handler.Last.Uri.AbsolutePath == "/kmr/v1/author/albums" && handler.Last.Router == "openapi.kugou.com" &&
        handler.Last.KgTid == "36" && body.RootElement.GetProperty("author_id").GetInt32() == 123 &&
        body.RootElement.GetProperty("page").GetInt32() == 2 && body.RootElement.GetProperty("pagesize").GetInt32() == 7 &&
        body.RootElement.GetProperty("sort").GetInt32() == 3 && body.RootElement.GetProperty("category").GetInt32() == 1 &&
        body.RootElement.GetProperty("area_code").GetString() == "all", "artist albums request protocol");

await client.InvokeRouteAsync("/artist/albums", new Dictionary<string, object?> { ["id"] = 456, ["sort"] = "new" });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.KgTid == "36" && body.RootElement.GetProperty("author_id").GetInt32() == 456 &&
        body.RootElement.GetProperty("sort").GetInt32() == 1, "artist albums generic route protocol");

await client.GetAlbumSongsTypedAsync(123, page: 2, pageSize: 30);
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Method == HttpMethod.Post && handler.Last.Uri.AbsolutePath == "/v1/album_audio/lite" &&
        handler.Last.Router == "openapi.kugou.com" && handler.Last.KgTid == "255" &&
        body.RootElement.GetProperty("album_id").GetInt32() == 123 &&
        body.RootElement.GetProperty("is_buy").GetString() == string.Empty &&
        body.RootElement.GetProperty("page").GetInt32() == 2 &&
        body.RootElement.GetProperty("pagesize").GetInt32() == 30, "album songs request protocol");

await client.GetMusicCommentsTypedAsync("123456789", page: 2, pageSize: 15);
Check(handler.Last.Uri.AbsolutePath == "/mcomment/v1/cmtlist" && handler.Last.Method == HttpMethod.Post &&
    handler.Last.Query["mixsongid"] == "123456789" && handler.Last.Query["ver"] == "6" &&
    handler.Last.Query["need_show_image"] == "1" && handler.Last.Query["p"] == "2" &&
    handler.Last.Query["pagesize"] == "15" && handler.Last.Query["show_classify"] == "1" &&
    handler.Last.Query["show_hotword_list"] == "1" && handler.Last.Query["extdata"] == "0" &&
    handler.Last.Query["code"] == "fc4be23b4e972707f36b8a828a93ba8a", "music comments request protocol");

await client.GetPlaylistCommentsTypedAsync("collection_123", page: 3, pageSize: 12);
Check(handler.Last.Uri.AbsolutePath == "/m.comment.service/v1/cmtlist" && handler.Last.Method == HttpMethod.Post &&
    handler.Last.Query["childrenid"] == "collection_123" && handler.Last.Query["need_show_image"] == "1" &&
    handler.Last.Query["p"] == "3" && handler.Last.Query["pagesize"] == "12" &&
    handler.Last.Query["show_classify"] == "1" && handler.Last.Query["show_hotword_list"] == "1" &&
    handler.Last.Query["code"] == "ca53b96fe5a1d9c22d71c8f522ef7c4f" &&
    handler.Last.Query["content_type"] == "0" && handler.Last.Query["tag"] == "5", "playlist comments request protocol");

handler.Responses.Enqueue("{\"error_code\":152,\"error_msg\":\"Parameter Error\"}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[]}}");
var before = handler.Requests.Count;
await client.SearchSongsTypedAsync("test");
Check(handler.Requests.Count == before + 2 && handler.Last.Uri.Host == "mobilecdn.kugou.com" && handler.Last.Uri.AbsolutePath == "/api/v3/search/song", "search fallback");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[]}}");
before = handler.Requests.Count;
await client.SearchSongsTypedAsync("test");
Check(handler.Requests.Count == before + 1, "empty successful search does not fall back");

await client.RegisterDeviceAsync();
Check(handler.Last.Uri.Host == "userservice.kugou.com" && handler.Last.Uri.AbsolutePath == "/risk/v3/r_register_dev" && handler.Last.Method == HttpMethod.Post, "device registration");
await client.CheckLoginQrAsync("test-qr");
Check(handler.Last.Query["dev"] == "TESTDEVICE" && handler.Last.Query["qrcode"] == "test-qr", "QR device");
await client.LoginByPasswordAsync("test-user", "test-password", "test-code");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("dev").GetString() == "TESTDEVICE" && body.RootElement.TryGetProperty("params", out _), "password login device and encrypted payload");

await client.GetPlaylistTracksNewTypedAsync("42", 2, 17);
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/v4/get_list_all_file_v3" && handler.Last.Router == "cloudlist.service.kugou.com" &&
        body.RootElement.GetProperty("listid").GetString() == "42" && body.RootElement.GetProperty("page").GetInt32() == 2 &&
        body.RootElement.GetProperty("pagesize").GetInt32() == 17 && !body.RootElement.TryGetProperty("show_relate_goods", out _), "playlist request");

await client.GetSongUrlNewAsync("test-hash", 123, ["128"], true);
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.Scheme == "https" && handler.Last.Uri.Host == "gateway.kugou.com" && handler.Last.Router == "tracker.kugou.com" &&
        body.RootElement.GetProperty("tracker_param").GetProperty("is_free_part").GetInt32() == 1, "song URL gateway");
Check(KugouApiCatalog.Get("/register/dev").Upstream.Contains("/risk/v3/") &&
    KugouApiCatalog.Get("/song/url/new").Router == "tracker.kugou.com", "catalog endpoints");

await client.InvokeRouteAsync("/effects/artist", new Dictionary<string, object?> { ["page"] = 2 });
Check(handler.Last.Uri.Host == "mobilecdngz.kugou.com" && handler.Last.Uri.AbsolutePath == "/api/v3/sound/list" &&
    handler.Last.Query["classify"] == "1" && handler.Last.Query["page"] == "2" && !handler.Last.Query.ContainsKey("appid"), "artist effects");
await client.InvokeRouteAsync("/effects/car/brand/lists", new Dictionary<string, object?> { ["rel_id"] = 7 });
Check(handler.Last.Query["classify"] == "5" && handler.Last.Query["rel_id"] == "7", "car effects");
await client.InvokeRouteAsync("/effects/brand/detail", new Dictionary<string, object?> { ["brand_id"] = 12 });
Check(handler.Last.Uri.AbsolutePath == "/api/v5/earphone/get_model" && handler.Last.Query["brand_id"] == "12", "brand detail");
await client.InvokeRouteAsync("/get/mode/info", new Dictionary<string, object?> { ["model_id"] = 4 });
Check(handler.Last.Uri.Host == "mobileservice.kugou.com" && handler.Last.Query["model_id"] == "4" && handler.Last.Query.ContainsKey("key") && handler.Last.Query.ContainsKey("appid"), "model info");
await client.InvokeRouteAsync("/effects/car/brand");
Check(handler.Last.Uri.AbsolutePath == "/api/v5/car_sound/get_brand" && !handler.Last.Query.ContainsKey("appid"), "car brand");
await client.InvokeRouteAsync("/effects/match");
Check(handler.Last.Uri.AbsolutePath == "/api/v5/earphone/match" && handler.Last.Query["version"] == "12460", "effects match");
await client.InvokeRouteAsync("/get/model");
Check(handler.Last.Uri.AbsolutePath == "/ocean/v6/sound/list" && handler.Last.Query["classify"] == "2,3" && handler.Last.Query["sort"] == "2", "model list");
await client.InvokeRouteDtoAsync("/effects/brand", null);
Check(handler.Last.Uri.AbsolutePath == "/api/v5/earphone/get_brand", "effect DTO route");

client.CookieStore.Set("userid", "42");
client.CookieStore.Set("token", "test-token");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[{\"singer\":[{\"singerid\":123,\"singername\":\"Test Singer\"}]}]}}");
var followedArtists = await client.GetFollowedArtistsTypedAsync();
using (var body = JsonDocument.Parse(handler.Last.Body))
{
    var payload = body.RootElement;
    Check(followedArtists.Items.Count == 1 && followedArtists.Items[0].Id == 123 &&
        followedArtists.Items[0].Name == "Test Singer" &&
        handler.Last.Method == HttpMethod.Post && handler.Last.Uri.AbsolutePath == "/v4/follow_list" &&
        handler.Last.Router == "relationuser.kugou.com" && handler.Last.Query["plat"] == "1" &&
        payload.GetProperty("merge").GetInt32() == 2 &&
        payload.GetProperty("need_iden_type").GetInt32() == 1 &&
        payload.GetProperty("ext_params").GetString() == "k_pic,jumptype,singerid,score" &&
        payload.GetProperty("userid").GetInt64() == 42 && payload.GetProperty("type").GetInt32() == 0 &&
        payload.GetProperty("id_type").GetInt32() == 0 &&
        payload.GetProperty("p").GetString() is { Length: 256 } followedArtistsProof &&
        followedArtistsProof.All(Uri.IsHexDigit) &&
        !body.RootElement.ToString().Contains("test-token", StringComparison.Ordinal), "followed artists request and mapping");
}
await client.InvokeRouteAsync("/artist/follow", new Dictionary<string, object?> { ["id"] = 123 });
using (var body = JsonDocument.Parse(handler.Last.Body))
{
    var payload = body.RootElement;
    Check(handler.Last.Method == HttpMethod.Post && handler.Last.Uri.AbsolutePath == "/followservice/v3/follow_singer" &&
        payload.GetProperty("plat").GetInt32() == 0 && payload.GetProperty("userid").GetInt64() == 42 &&
        payload.GetProperty("singerid").GetInt64() == 123 && payload.GetProperty("source").GetInt32() == 7 &&
        payload.GetProperty("p").GetString() is { Length: 256 } encryptedKey &&
        encryptedKey.All(Uri.IsHexDigit) &&
        payload.GetProperty("params").GetString() is { Length: > 0 } encryptedParams &&
        encryptedParams.Length % 32 == 0 && encryptedParams.All(Uri.IsHexDigit) &&
        !body.RootElement.ToString().Contains("test-token", StringComparison.Ordinal) &&
        long.TryParse(handler.Last.Query["clienttime"], out _), "artist follow encrypted request");
}
await client.InvokeRouteAsync("/artist/unfollow", new Dictionary<string, object?> { ["id"] = 123 });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/followservice/v3/unfollow_singer" &&
        body.RootElement.GetProperty("singerid").GetInt64() == 123 &&
        body.RootElement.GetProperty("p").GetString() is { Length: 256 }, "artist unfollow encrypted request");
client.CookieStore.Remove("token");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/artist/follow", new Dictionary<string, object?> { ["id"] = 123 });
    throw new InvalidOperationException("Artist follow without login was accepted.");
}
catch (InvalidOperationException exception) when (exception.Message.Contains("logged-in", StringComparison.Ordinal)) { }
Check(handler.Requests.Count == before, "artist follow login required");
client.CookieStore.Set("token", "test-token");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/artist/follow", new Dictionary<string, object?> { ["id"] = 0 });
    throw new InvalidOperationException("Invalid artist ID was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "artist follow ID validation");
await client.InvokeRouteAsync("/user/friends");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.Host == "relationuser.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/friends_list" &&
        handler.Last.Query.Count == 1 && body.RootElement.GetProperty("userid").GetInt64() == 42 &&
        body.RootElement.TryGetProperty("p", out _), "friends authentication");
await client.InvokeRouteAsync("/user/fans");
Check(handler.Last.Uri.AbsolutePath == "/v2/fans_list", "fans route");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/user/follow/add");
    throw new InvalidOperationException("Missing follow target was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "follow target validation");
await client.InvokeRouteAsync("/user/follow/add", new Dictionary<string, object?> { ["tuid"] = 123 });
Check(handler.Last.Uri.AbsolutePath == "/v2/follow" && handler.Last.Router == "relation.user.kugou.com" && handler.Last.Query.Count == 1, "follow route");
await client.InvokeRouteAsync("/user/follow/del", new Dictionary<string, object?> { ["t_userid"] = 123 });
Check(handler.Last.Uri.AbsolutePath == "/v1/unfollow" && handler.Last.Router == "relationuser.kugou.com", "unfollow route");
await client.InvokeRouteDtoAsync("/user/purchased/songs", KugouRouteRequestDto.FromParameters(("page", 2)));
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("page").GetInt32() == 2 && body.RootElement.GetProperty("pagesize").GetInt32() == 50 &&
        body.RootElement.GetProperty("need_audio_info").GetInt32() == 1, "purchased songs DTO defaults");
await client.InvokeRouteAsync("/user/purchased/albums");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("pagesize").GetInt32() == 15, "purchased albums defaults");
await client.InvokeRouteAsync("/user/info");
Check(handler.Last.Uri.Host == "relation.user.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/get_my_userinfo", "user info");
await client.InvokeRouteAsync("/user/update", new Dictionary<string, object?> { ["signature"] = "" });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.Query == "" && body.RootElement.GetProperty("data").GetProperty("signature").GetString() == "", "clear profile field");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/user/update", new Dictionary<string, object?> { ["nickname"] = "" });
    throw new InvalidOperationException("Empty profile update was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "profile update validation");

await client.InvokeRouteAsync("/artist/audios/new", new Dictionary<string, object?> { ["id"] = 7, ["sort"] = "hot" });
Check(handler.Last.Uri.AbsolutePath == "/openapi/kmr/v2/audio_group/author" && handler.Last.Query["author_id"] == "7" &&
    handler.Last.Query["sort"] == "1" && handler.Last.Query["pagesize"] == "30", "artist audios");
await client.InvokeRouteAsync("/sheet/collection", new Dictionary<string, object?> { ["position"] = 0 });
Check(handler.Last.Uri.AbsolutePath == "/miniyueku/v1/opern_square/get_home_module_config" &&
    handler.Last.Query["position"] == "0" && handler.Last.Query.ContainsKey("srcappid"), "sheet collection");
await client.InvokeRouteAsync("/youth/channel/song/list", new Dictionary<string, object?> { ["global_collection_id"] = "5" });
Check(handler.Last.Uri.Host == "youth.kugou.com" && handler.Last.Query["pagesize"] == "20" && handler.Last.Query["types"] == "2", "channel song list");

await client.InvokeRouteAsync("/playlist/sort", new Dictionary<string, object?> { ["data"] = "9|0|1,10|1|2", ["total_ver"] = 4 });
Check(handler.Last.Uri.AbsolutePath == "/v1/modify_list_sort" && handler.Last.Router == "cloudlist.service.kugou.com" &&
    handler.Last.Query.ContainsKey("p") && handler.Last.Query.ContainsKey("key") && !handler.Last.Query.ContainsKey("signature") &&
    !handler.Last.Body.Contains("listid"), "encrypted playlist sort");
await client.InvokeRouteDtoAsync("/playlist/tracks/sort", KugouRouteRequestDto.FromParameters(("listid", 9), ("data", "20|1")));
Check(handler.Last.Uri.AbsolutePath == "/v1/modify_song_sort", "playlist track sort DTO");
await client.InvokeRouteAsync("/playlist/pic", new Dictionary<string, object?> { ["data"] = "9|0|https://example.invalid/test.jpg" });
Check(handler.Last.Uri.AbsolutePath == "/v1/modify_list_pic", "playlist cover");
await client.InvokeRouteAsync("/playlist/update", new Dictionary<string, object?> { ["listid"] = 9, ["name"] = "test" });
Check(handler.Last.Uri.AbsolutePath == "/v1/modify_list", "playlist update");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[{\"listid\":9,\"global_collection_id\":\"own-list\",\"list_create_userid\":42,\"type\":0,\"sort\":7,\"tags\":\"rock\",\"intro\":\"keep this\"},{\"listid\":10,\"list_create_userid\":55,\"type\":1}]}}");
var editablePlaylistMetadata = (await client.GetUserPlaylistsTypedAsync()).Items;
Check(editablePlaylistMetadata[0].ListCreateUserid == 42 && editablePlaylistMetadata[0].Type == 0 &&
    editablePlaylistMetadata[0].Sort == 7 && editablePlaylistMetadata[0].Tags == "rock" &&
    editablePlaylistMetadata[1].Type == 1, "playlist editing retains owner, category, sort and tags");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[{\"fileid\":123,\"audio_id\":456},{\"audio_id\":789}]}}");
var removableTracks = (await client.GetPlaylistTracksNewTypedAsync("9")).Items;
Check(removableTracks[0].FileId == 123 && removableTracks[1].FileId is null,
    "playlist removal never treats an audio ID as a playlist file ID");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/playlist/sort", new Dictionary<string, object?> { ["data"] = "invalid" });
    throw new InvalidOperationException("Invalid sort entry was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "invalid sort is not sent");
handler.Responses.Enqueue("not a valid encrypted response");
try
{
    await client.InvokeRouteAsync("/playlist/update", new Dictionary<string, object?> { ["listid"] = 9 });
    throw new InvalidOperationException("Invalid encrypted response was accepted.");
}
catch (InvalidDataException) { }

handler.Responses.Enqueue("{\"status\":1,\"data\":{\"auth\":\"fake-auth\"}}");
await client.InvokeRouteAsync("/user/verify");
Check(handler.Last.Uri.Host == "gateway.kugou.com" && handler.Last.Router == "trackercdngz.kugou.com" &&
    client.CookieStore.Get("auth") == "fake-auth", "user verification");
await client.InvokeRouteAsync("/song/auth", new Dictionary<string, object?> { ["hash"] = "ABCD", ["album_audio_id"] = 3 });
Check(handler.Last.Query["hash"] == "abcd" && handler.Last.Query["authorization"] == "fake-auth", "song authorization");
await client.InvokeRouteAsync("/song/url/auth", new Dictionary<string, object?> { ["hash"] = "ABCD", ["quality"] = "piano" });
Check(handler.Last.Uri.AbsolutePath == "/tracker/v5/url" && handler.Last.Query["quality"] == "magic_piano" &&
    handler.Last.Query.ContainsKey("key") && handler.Last.Query.ContainsKey("signature"), "authorized song URL");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"auth\":\"fake-song-auth\",\"open_time\":123}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{}}");
before = handler.Requests.Count;
await client.InvokeRouteAsync("/song/url/auth/merge", new Dictionary<string, object?> { ["hash"] = "ABCD" });
Check(handler.Requests.Count == before + 2 && handler.Last.Query["auth"] == "fake-song-auth" &&
    handler.Last.Query["open_time"] == "123", "merged song authorization");
handler.Responses.Enqueue("{\"status\":0,\"data\":{}}");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/song/url/auth/merge");
    throw new InvalidOperationException("Missing authorization was accepted.");
}
catch (InvalidDataException) { }
Check(handler.Requests.Count == before + 1, "failed authorization does not request URL");

await client.InvokeRouteAsync("/team/history", new Dictionary<string, object?> { ["page"] = 2 });
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/get_team_record" && handler.Last.Query["page"] == "2" &&
    handler.Last.Query["page_size"] == "10" && handler.Last.Query["token"].StartsWith("h5") &&
    handler.Last.Query["token"].Length == 258, "team history authentication");
CheckTeamSignature(handler.Last);
await client.InvokeRouteDtoAsync("/team/join", KugouRouteRequestDto.FromParameters(("team_code", "test")));
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/join_team" && handler.Last.Method == HttpMethod.Post, "join team");
CheckTeamSignature(handler.Last);
await client.InvokeRouteAsync("/team/my", new Dictionary<string, object?> { ["period_id"] = "1" });
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/create_team", "create team");
CheckTeamSignature(handler.Last);
await client.InvokeRouteAsync("/team/my/info", new Dictionary<string, object?> { ["period_id"] = "1" });
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/get_my_team_info" && handler.Last.Query["period_id"] == "1", "team info");
await client.InvokeRouteAsync("/team/my/status", new Dictionary<string, object?> { ["period_id"] = "1" });
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/get_user_status", "team status");
await client.InvokeRouteAsync("/team/period/info");
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/ut/get_period_info", "team period");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/team/join");
    throw new InvalidOperationException("Missing team code was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "team input validation");

await client.InvokeRouteAsync("/user/grade/info");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.Host == "userinfo.user.kugou.com" && handler.Last.Query.Count == 1 &&
        body.RootElement.GetProperty("clientver").GetString() == "10597" && !body.RootElement.TryGetProperty("d_sec", out _), "grade query");
await client.InvokeRouteAsync("/user/grade/info", new Dictionary<string, object?> { ["d_sec"] = 100, ["diff_sec"] = 2 });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("d_sec").GetInt64() == 100 && body.RootElement.GetProperty("diff_sec").GetInt64() == 2, "grade report");
await client.InvokeRouteAsync("/user/preference");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/userpreferservice/v1/get_user_conf" &&
        body.RootElement.TryGetProperty("p", out _) && body.RootElement.TryGetProperty("params", out _) &&
        !handler.Last.Body.Contains("test-token"), "preference encryption");
await client.InvokeRouteDtoAsync("/user/preference/update", KugouRouteRequestDto.FromParameters(("lang", "")));
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("data").GetProperty("lang").GetString() == "", "clear preference");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/user/preference/update");
    throw new InvalidOperationException("Empty preference update was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "preference validation");

await client.InvokeRouteAsync("/blacklist/list", new Dictionary<string, object?> { ["label"] = "singer", ["pagesize"] = 900 });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("source").GetInt32() == 4 && body.RootElement.GetProperty("pagesize").GetInt32() == 500, "blacklist page cap");
await client.InvokeRouteAsync("/blacklist", new Dictionary<string, object?> { ["hash"] = "ABCD", ["isDelete"] = true });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("action").GetString() == "delete" &&
        body.RootElement.GetProperty("items")[0].GetProperty("k").GetString() == "abcd", "blacklist edit");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/blacklist");
    throw new InvalidOperationException("Missing blacklist key was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "blacklist validation");
await client.InvokeRouteDtoAsync("/user/batch/union/vipinfo", KugouRouteRequestDto.FromParameters(("userids", "1,2,2,0")));
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("useridlist").GetArrayLength() == 2, "VIP batch deduplication");
before = handler.Requests.Count;
var emptyVipBatch = await client.InvokeRouteAsync("/user/batch/union/vipinfo");
Check(handler.Requests.Count == before && emptyVipBatch.BodyText.Contains("busi_vip"), "empty VIP batch");

await client.InvokeRouteDtoAsync("/ai/recommend/song", KugouRouteRequestDto.FromParameters(("source", 1), ("page", 2)));
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("source").GetInt32() == 1 && body.RootElement.GetProperty("page").GetInt32() == 2, "AI recommendation");
await client.InvokeRouteAsync("/home/discover");
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Query["clientver"] == "20809" && body.RootElement.GetProperty("go_ky_extra").GetArrayLength() == 3, "home discovery");
await client.InvokeRouteAsync("/longaudio/album/list", new Dictionary<string, object?> { ["page"] = -3 });
Check(handler.Last.Query["page"] == "1" && handler.Last.Query["free"] == "1" && handler.Last.Query["tag_id"] == "906", "audiobook album defaults");
await client.InvokeRouteAsync("/longaudio/search", new Dictionary<string, object?> { ["keywords"] = "test" });
Check(handler.Last.Query["keyword"] == "test" && handler.Last.Query["filter"] == "12" && handler.Last.Query["userid"] == "42", "audiobook search");
await client.InvokeRouteAsync("/longaudio/tag/list");
Check(handler.Last.Router == "longaudio.kugou.com" && handler.Last.Query["clientver"] == "20789", "audiobook tags");

await client.InvokeRouteAsync("/song/barrage", new Dictionary<string, object?> { ["hash"] = "test-hash" });
Check(handler.Last.Uri.AbsolutePath == "/index.php" && handler.Last.Query["r"] == "comments/getCommentWithLike" &&
    handler.Last.Query["code"] == "articulossong" && handler.Last.Query["extdata"] == "test-hash" &&
    !handler.Last.Query.ContainsKey("signature"), "song barrage list");
handler.Responses.Enqueue("{\"childrenid\":\"55\",\"list\":[{\"special_child_name\":\"song\"}]}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
await client.InvokeRouteAsync("/song/barrage/send", new Dictionary<string, object?> { ["hash"] = "test-hash", ["content"] = "hello" });
Check(handler.Requests.Count == before + 2 && handler.Last.Query["childrenid"] == "55" &&
    handler.Last.Query["r"] == "commentsv3/add" && handler.Last.Query["childrenname"] == "song", "song barrage resolution");
await client.InvokeRouteAsync("/video/barrage", new Dictionary<string, object?> { ["video_id"] = "22" });
Check(handler.Last.Query["code"] == "db3664c219a6e350b00ab08d7f723a79" && handler.Last.Query["childrenid"] == "22", "video barrage");
await client.InvokeRouteAsync("/video/barrage/send", new Dictionary<string, object?> { ["video_id"] = "22", ["content"] = "test" });
Check(handler.Last.Method == HttpMethod.Get && handler.Last.Query["r"] == "comments/addcomment", "send video barrage");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"list\":[]}}");
await client.GetAlbumCommentsTypedAsync("album-1", page: 2, pageSize: 15);
Check(handler.Last.Uri.AbsolutePath == "/m.comment.service/v1/cmtlist" &&
    handler.Last.Query["childrenid"] == "album-1" && handler.Last.Query["need_show_image"] == "1" &&
    handler.Last.Query["p"] == "2" && handler.Last.Query["pagesize"] == "15" &&
    handler.Last.Query["show_classify"] == "1" && handler.Last.Query["show_hotword_list"] == "1" &&
    handler.Last.Query["code"] == "94f1792ced1df89aa68a7939eaf2efca", "album comment list");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"list\":[]}}");
await client.GetAlbumCommentsTypedAsync("album-1", page: -3, pageSize: 0, showClassify: false, showHotwordList: false);
Check(handler.Last.Query["p"] == "1" && handler.Last.Query["pagesize"] == "30" &&
    handler.Last.Query["show_classify"] == "0" && handler.Last.Query["show_hotword_list"] == "0",
    "album comment pagination defaults");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"list\":[]}}");
await client.GetFloorCommentsTypedAsync("album-1", "comment-1", resourceType: "album", page: 2, pageSize: 10);
Check(handler.Last.Uri.AbsolutePath == "/m.comment.service/v1/hot_replylist" &&
    handler.Last.Query["childrenid"] == "album-1" && handler.Last.Query["tid"] == "comment-1" &&
    handler.Last.Query["code"] == "94f1792ced1df89aa68a7939eaf2efca" &&
    handler.Last.Query["need_show_image"] == "1" && handler.Last.Query["p"] == "2" &&
    handler.Last.Query["pagesize"] == "10", "album floor comments");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"list\":[]}}");
await client.GetFloorCommentsTypedAsync("song-1", "comment-2", "mix-1", resourceType: "song");
Check(handler.Last.Uri.AbsolutePath == "/mcomment/v1/hot_replylist" &&
    handler.Last.Query["childrenid"] == "song-1" && handler.Last.Query["mixsongid"] == "mix-1" &&
    handler.Last.Query["code"] == "fc4be23b4e972707f36b8a828a93ba8a", "song floor comments");
await client.InvokeRouteDtoAsync("/comment/music/send", KugouRouteRequestDto.FromParameters(("special_id", "55"), ("name", "song"), ("content", "test")));
Check(handler.Last.Query["code"] == "fc4be23b4e972707f36b8a828a93ba8a" && handler.Last.Method == HttpMethod.Post, "send song comment");
await client.InvokeRouteAsync("/comment/album/send", new Dictionary<string, object?> { ["album_id"] = "1", ["name"] = "album", ["content"] = "test" });
Check(handler.Last.Query["code"] == "94f1792ced1df89aa68a7939eaf2efca", "send album comment");
await client.InvokeRouteAsync("/comment/playlist/send", new Dictionary<string, object?> { ["playlist_id"] = "2", ["name"] = "list", ["content"] = "test" });
Check(handler.Last.Query["code"] == "ca53b96fe5a1d9c22d71c8f522ef7c4f", "send playlist comment");
await client.InvokeRouteAsync("/comment/floor/send", new Dictionary<string, object?> { ["special_id"] = "55", ["name"] = "song", ["tid"] = "3", ["content"] = "reply" });
Check(handler.Last.Query["r"] == "commentsv2/reply" && handler.Last.Query["is_t"] == "1", "reply comment");
await client.InvokeRouteAsync("/comment/floor/send", new Dictionary<string, object?>
{
    ["special_id"] = "55", ["name"] = "song", ["tid"] = "3", ["pid"] = "27", ["is_t"] = "0",
    ["reply_user_name"] = "listener", ["reply_content"] = "original reply", ["content"] = "response"
});
Check(handler.Last.Query["r"] == "commentsv2/reply" && handler.Last.Query["pid"] == "27" &&
    handler.Last.Query["is_t"] == "0" && handler.Last.Query["content"] == "response//@listener:original reply",
    "reply to a specific comment");
await client.InvokeRouteAsync("/comment/music/del", new Dictionary<string, object?> { ["special_id"] = "55", ["cid"] = "3" });
Check(handler.Last.Query["r"] == "commentsv2/delcomment" && handler.Last.Query["cid"] == "3", "delete comment");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/video/barrage/send", new Dictionary<string, object?> { ["content"] = "test" });
    throw new InvalidOperationException("Missing video ID was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "barrage validation");

await client.InvokeRouteAsync("/listen/together/chat", new Dictionary<string, object?>
{
    ["operation"] = "send", ["room_id"] = "test-room", ["message"] = "hello"
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/rmservice/v1/group/chat" &&
        body.RootElement.GetProperty("groupid").GetString() == "test-room" &&
        body.RootElement.GetProperty("message").GetProperty("alert").GetString() == "hello", "listening chat");
await client.InvokeRouteAsync("/listen/together/discovery", new Dictionary<string, object?>
{
    ["operation"] = "channel_search", ["keyword"] = "outer",
    ["body"] = "{\"operation\":\"genting_recommend\",\"page\":2}"
});
Check(handler.Last.Uri.Host == "concepts.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/genting/recommend" &&
    handler.Last.Query["page"] == "2" && handler.Last.Body == "{}", "listening body override");
await client.InvokeRouteAsync("/listen/together/room", new Dictionary<string, object?>
{
    ["operation"] = "create", ["biz"] = "1000", ["biz_defined_data"] = "[]"
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("biz_defined_data")[0].GetProperty("key").GetString() == "lyric_switch", "study room defaults");
await client.InvokeRouteAsync("/listen/together/study", new Dictionary<string, object?>
{
    ["operation"] = "configure", ["music_type"] = 3, ["allow_chat"] = 0
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Query["page_id"] == "711357575" && body.RootElement.GetProperty("allow_chat").GetInt32() == 0 &&
        body.RootElement.GetProperty("white_noise_type").GetInt32() == 1, "study configuration");
await client.InvokeRouteAsync("/listen/together/music", new Dictionary<string, object?>
{
    ["operation"] = "recent_playlist", ["roomid"] = "test-room"
});
Check(handler.Last.Body == "" && handler.Last.Uri.AbsolutePath == "/youth/v1/genting/music_recent_list", "empty recent playlist body");
await client.InvokeRouteAsync("/listen/together/music", new Dictionary<string, object?>
{
    ["operation"] = "playback_url", ["roomid"] = "test-room", ["hash"] = "test-hash"
});
Check(handler.Last.Query["page_id"] == "147780134" && handler.Last.Query["ppage_id"] == "356753938" &&
    !handler.Last.Query.ContainsKey("roomid"), "music playback page context");
var audioInputs = Enumerable.Range(0, 52).Select(index => new Dictionary<string, object?>
{
    ["hash"] = "hash" + index, ["mixSongId"] = "mix" + index
}).ToArray();
await client.InvokeRouteAsync("/listen/together/music", new Dictionary<string, object?>
{
    ["operation"] = "initialize", ["audios"] = audioInputs, ["sendall"] = 0
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("audios").GetArrayLength() == 50 &&
        body.RootElement.GetProperty("audios")[0].GetProperty("mixsongid").GetString() == "mix0" &&
        body.RootElement.GetProperty("sendall").GetInt32() == 0, "music audio limit");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/listen/together/music", new Dictionary<string, object?> { ["operation"] = "unknown" });
    throw new InvalidOperationException("Unknown listening operation was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "unknown listening operation");

await client.InvokeRouteAsync("/playlist/share/official", new Dictionary<string, object?> { ["id"] = "test-list", ["type"] = 2 });
Check(handler.Last.Uri.Host == "t.service.kugou.com" && handler.Last.Query["url"].Contains("global_specialid=test-list") &&
    handler.Last.Query["url"].Contains("cType=1") && handler.Last.Query.Count == 4, "official playlist sharing");
var escapedShare = KugouLiteClient.BuildPlaylistShareUrl("list&cType=9", true, "42");
Check(escapedShare.Contains("global_specialid=list%26cType%3D9") && escapedShare.EndsWith("&cType=0"),
    "playlist share IDs cannot inject query parameters");
await client.InvokeRouteAsync("/user/visitors", new Dictionary<string, object?> { ["t_userid"] = 123, ["page"] = 2 });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.Host == "usercenter.kugou.com" && handler.Last.Uri.AbsolutePath == "/v2/get_visitors" &&
        handler.Last.Query["appid"] == "3116" && handler.Last.Query.ContainsKey("signature") &&
        body.RootElement.GetProperty("t_userid").GetInt64() == 123 && body.RootElement.GetProperty("p").GetString()!.Length == 256,
        "visitors authentication");
await client.InvokeRouteAsync("/mv/collect", new Dictionary<string, object?> { ["id"] = 7 });
Check(handler.Last.Uri.Host == "collectservice.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/collect" &&
    handler.Last.Method == HttpMethod.Post && handler.Last.Query.ContainsKey("p") && !handler.Last.Query.ContainsKey("signature"), "MV collection");
await client.InvokeRouteAsync("/mv/collect/del", new Dictionary<string, object?> { ["id"] = 7 });
Check(handler.Last.Uri.AbsolutePath == "/v1/cancel_collect", "MV collection removal");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/mv/collect");
    throw new InvalidOperationException("Missing MV ID was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "MV collection validation");

await client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
{
    ["operation"] = "add_task", ["url"] = "https://example.test/playlist"
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/assetservice/import/v1/add_task" &&
        body.RootElement.GetProperty("task_type").GetInt32() == 0 &&
        body.RootElement.GetProperty("url").GetString() == "https://example.test/playlist", "import URL task");
await client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
{
    ["operation"] = "query_task_status", ["ids"] = "1,2,invalid,3"
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("ids").GetArrayLength() == 3, "import status IDs");
foreach (var input in new[] { "9007199254740993", "[9007199254740993,2]" })
{
    await client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
    {
        ["operation"] = "query_task_status", ["ids"] = input
    });
    using var body = JsonDocument.Parse(handler.Last.Body);
    var ids = body.RootElement.GetProperty("ids");
    Check(ids.GetArrayLength() == (input.StartsWith('[') ? 2 : 1) &&
        ids[0].GetInt64() == 9007199254740993, "import single/array IDs preserve integer precision");
}
await client.InvokeRouteAsync("/import/playlist", new Dictionary<string, object?>
{
    ["operation"] = "query_task", ["show_missed"] = 0, ["page"] = -2
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/pubsongs/v1/query_task" && body.RootElement.GetProperty("page").GetInt32() == 1 &&
        body.RootElement.GetProperty("show_missed").GetInt32() == 0, "import query pagination");

await client.InvokeRouteAsync("/discovery/card/channel", new Dictionary<string, object?> { ["bi_index"] = 2 });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/youth/api/channel/v3/get_featured_channel" &&
        handler.Last.Query["clientver"] == "11621" && handler.Last.Query["bi_index"] == "2" &&
        body.RootElement.GetProperty("playlist_ver").GetInt32() == 2, "channel discovery card");
await client.InvokeRouteAsync("/discovery/card/lab");
Check(handler.Last.Method == HttpMethod.Get && handler.Last.Query["card_id"] == "3105" &&
    handler.Last.Uri.AbsolutePath == "/youth/v1/song/lab_feature_list", "lab discovery card");
await client.InvokeRouteAsync("/discovery/card/longaudio", new Dictionary<string, object?> { ["album_playlist"] = "[{\"ID\":123}]" });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(body.RootElement.GetProperty("album_playlist")[0].GetProperty("ID").GetInt32() == 123, "long audio discovery history");
await client.InvokeRouteAsync("/discovery/card/single", new Dictionary<string, object?> { ["card_id"] = 3004 });
Check(handler.Last.Query["pagesize"] == "10" && handler.Last.Query["card_id"] == "3004", "single discovery card defaults");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/discovery/card/single", new Dictionary<string, object?> { ["card_id"] = 9999 });
    throw new InvalidOperationException("Unknown discovery card was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "discovery card validation");

handler.Responses.Enqueue("{\"status\":1,\"data\":{\"responses\":[{\"module\":\"y_song_module_1\",\"body\":\"{\\\"ok\\\":1}\"}]}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"responses\":[{\"module\":\"y_lab\",\"body\":\"{\\\"ok\\\":2}\"}]}}");
before = handler.Requests.Count;
var cardsResult = await client.InvokeRouteAsync("/discovery/card/recommend", new Dictionary<string, object?>
{
    ["cards"] = "3001,3106", ["full"] = true, ["parse"] = true
});
using (var json = cardsResult.TryParseJson())
    Check(handler.Requests.Count == before + 2 && handler.Last.Uri.AbsolutePath == "/card/v1/pxy/listen" &&
        json!.RootElement.GetProperty("data").GetProperty("batch_count").GetInt32() == 2 &&
        json.RootElement.GetProperty("data").GetProperty("responses")[0].GetProperty("body").GetProperty("ok").GetInt32() == 1,
        "discovery batch pagination and parsing");

handler.Responses.Enqueue("{\"status\":1,\"data\":{\"userid\":42}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"userid\":42}}");
before = handler.Requests.Count;
var authResult = await client.InvokeRouteAsync("/login/qr/authorize", new Dictionary<string, object?> { ["qrcode"] = "test-qr" });
using (var json = authResult.TryParseJson())
    Check(handler.Requests.Count == before + 2 && handler.Last.Uri.AbsolutePath == "/v2/authorize" &&
        json!.RootElement.GetProperty("data").GetProperty("authorized").GetBoolean(), "QR authorization");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"userid\":999}}");
before = handler.Requests.Count;
authResult = await client.InvokeRouteAsync("/login/qr/authorize", new Dictionary<string, object?> { ["qrcode"] = "test-qr" });
using (var json = authResult.TryParseJson())
    Check(handler.Requests.Count == before + 1 && !json!.RootElement.GetProperty("data").GetProperty("authorized").GetBoolean(),
        "QR mismatched scan does not authorize");

await client.InvokeRouteAsync("/album/dycover", new Dictionary<string, object?> { ["album_audio_id"] = "11,12", ["album_id"] = "5,0" });
using (var data = JsonDocument.Parse(handler.Last.Query["data"]))
    Check(handler.Last.Uri.Host == "kmrcdn.service.kugou.com" && handler.Last.Query["appid"] == "1005" &&
        handler.Last.Query["clientver"] == "20489" && data.RootElement[0].GetProperty("album_id").GetInt64() == 5 &&
        !data.RootElement[1].TryGetProperty("album_id", out _), "album dynamic cover");

handler.Responses.Enqueue("{\"status\":1,\"data\":[[{\"album_audio_id\":23,\"audio_info\":{\"audio_id\":45,\"hash\":\"abc\"},\"songname\":\"sample\"}],null]}");
var matchResult = await client.InvokeRouteAsync("/user/cloud/match", new Dictionary<string, object?>
{
    ["hash"] = "ABC,DEF", ["album_audio_id"] = "23"
});
using (var requestBody = JsonDocument.Parse(handler.Last.Body))
using (var resultBody = matchResult.TryParseJson())
    Check(handler.Last.Uri.AbsolutePath == "/v2/album_audio/audio" &&
        requestBody.RootElement.GetProperty("data")[1].GetProperty("album_audio_id").GetString() == "23" &&
        resultBody!.RootElement.GetProperty("match").GetProperty("audio_id").GetInt64() == 45 &&
        resultBody.RootElement.GetProperty("match_list").GetArrayLength() == 1, "cloud song matching");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[{\"audio_info\":{\"audio_id\":45},\"kv_id\":1234,\"songname\":\"sample\"}]}}");
var cloudList = await client.GetUserCloudTypedAsync(page: 2, pageSize: 17);
var cloudSongWithFileId = cloudList.Items.Single();
Check(handler.Last.Uri.Host == "mcloudservice.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/get_list" &&
    handler.Last.Query.ContainsKey("p") && !handler.Last.Query.ContainsKey("page") &&
    handler.Last.Body.Length > 0 && !handler.Last.Body.StartsWith('{'), "cloud list AES/RSA request");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"info\":[{\"audio_info\":{\"audio_id\":45},\"songname\":\"sample\"}]}}");
var cloudSongWithoutFileId = (await client.GetUserCloudTypedAsync()).Items.Single();
Check(cloudSongWithFileId.FileId == 1234 && cloudSongWithFileId.MixSongId == 45 &&
    cloudSongWithoutFileId.FileId is null, "cloud deletion requires an explicit file ID");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"url\":[\"https://example.com/cloud.mp3\"]}}");
before = handler.Requests.Count;
var cloudSource = await client.ResolveSongAudioUrlTypedAsync(new KugouSong { Hash = "ABCDEF", Source = "cloud" });
var expectedCloudKey = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(
    System.Text.Encoding.UTF8.GetBytes("musiccloundabcdef20026ebd1ac3134c880bda6a2194537843caa0162e2e7"))).ToLowerInvariant();
Check(handler.Requests.Count == before + 1 &&
    handler.Last.Uri.AbsolutePath == "/bsstrackercdngz/v2/query_musicclound_url" &&
    handler.Last.Query["hash"] == "abcdef" && handler.Last.Query["key"] == expectedCloudKey &&
    handler.Last.Query["bucket"] == "musicclound" && handler.Last.Query["pid"] == "20026" &&
    handler.Last.Query["kv_id"] == "2" && handler.Last.Query["ssa_flag"] == "is_fromtrack" &&
    cloudSource.Url == "https://example.com/cloud.mp3", "cloud playback uses signed cloud URL without public tracker");
handler.Responses.Enqueue("{\"status\":0,\"error_code\":20010}");
before = handler.Requests.Count;
var rejectedCloudSource = await client.ResolveSongAudioUrlTypedAsync(new KugouSong { Hash = "ABCDEF", Source = "cloud" });
Check(handler.Requests.Count == before + 1 && string.IsNullOrEmpty(rejectedCloudSource.Url),
    "cloud URL failure is preserved without falling back to an unrelated public recording");
await client.InvokeRouteAsync("/user/cloud/del", new Dictionary<string, object?> { ["fileids"] = "1,2" });
Check(handler.Last.Uri.Host == "mcloudservice.kugou.com" && handler.Last.Uri.AbsolutePath == "/v1/del_files" &&
    handler.Last.Query.ContainsKey("p") && !handler.Last.Query.ContainsKey("signature"), "cloud deletion encryption");
handler.Responses.Enqueue("{\"status\":1,\"error_code\":0}");
await client.InvokeRouteAsync("/playlist/del", new Dictionary<string, object?>
{
    ["listid"] = 123456, ["userid"] = "987", ["token"] = "test-token"
});
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Method == HttpMethod.Post && handler.Last.Uri.AbsolutePath == "/cloudlist.service/v3/delete_list" &&
        handler.Last.Router is null && body.RootElement.GetProperty("userid").GetInt64() == 987 &&
        body.RootElement.GetProperty("token").GetString() == "test-token" &&
        body.RootElement.GetProperty("listid").GetInt32() == 123456 &&
        body.RootElement.GetProperty("total_ver").GetInt32() == 0 &&
        body.RootElement.GetProperty("type").GetInt32() == 0 &&
        handler.Last.Query.ContainsKey("signature"), "playlist deletion uses the current v3 request protocol");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/playlist/del", new Dictionary<string, object?> { ["listid"] = 0 });
    throw new InvalidOperationException("Invalid playlist ID was accepted.");
}
catch (ArgumentOutOfRangeException) { }
Check(handler.Requests.Count == before, "invalid playlist ID rejected before request");

var testImage = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0, 0, 0, 0, 0, 0, 0, 0 };
handler.Responses.Enqueue("{\"IsSuccess\":true,\"FileName\":[\"test.png\"]}");
var imageResult = await client.InvokeRouteAsync("/playlist/pic/upload", new Dictionary<string, object?> { ["data"] = testImage });
using (var json = imageResult.TryParseJson())
    Check(handler.Last.Uri.AbsolutePath == "/imageupload/stream.php" && handler.Last.Query["type"] == "custom" &&
        json!.RootElement.GetProperty("status").GetInt32() == 1, "playlist image upload");
handler.Responses.Enqueue("{\"IsSuccess\":true,\"FileName\":[\"test.png\"]}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
imageResult = await client.InvokeRouteAsync("/user/update/avatar", new Dictionary<string, object?> { ["imgFile"] = testImage });
using (var json = imageResult.TryParseJson())
    Check(handler.Requests.Count == before + 2 && handler.Last.Uri.AbsolutePath == "/v1/update_userinfo" &&
        json!.RootElement.GetProperty("photo").GetString() == "test.png", "avatar upload and update");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/playlist/pic/upload", new Dictionary<string, object?> { ["data"] = new byte[12] });
    throw new InvalidOperationException("Invalid image was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "invalid image rejected");

handler.Responses.Enqueue("{\"status\":0,\"error_code\":20018}");
await client.InvokeRouteAsync("/login/qq", new Dictionary<string, object?> { ["openid"] = "test-openid", ["access_token"] = "test-qq-token" });
using (var body = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/v6/login_by_openplat" && handler.Last.Router == "login.user.kugou.com" &&
        body.RootElement.GetProperty("partnerid").GetInt32() == 1 && body.RootElement.GetProperty("third_appid").GetString() == "101706348" &&
        body.RootElement.GetProperty("params").GetString() != "test-qq-token", "QQ login encryption");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/login/qq", new Dictionary<string, object?> { ["openid"] = "test-openid" });
    throw new InvalidOperationException("Missing QQ token was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "QQ login validation");

await client.InvokeRouteAsync("/user/follow/chat", new Dictionary<string, object?>
{
    ["tuid"] = 123, ["alert"] = "hello/test"
});
using (var json = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Router == "msg.mobile.kugou.com" && handler.Last.Body.Contains("\\/") &&
        json.RootElement.GetProperty("message").GetProperty("alert").GetString() == "hello/test", "follow chat text");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"authorization\":\"test-auth\"}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"x-bss-bucket\":\"imagemsg\",\"x-bss-filename\":\"test.jpg\"}}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
await client.InvokeRouteAsync("/user/follow/chat", new Dictionary<string, object?>
{
    ["tuid"] = 123, ["msgtype"] = 202, ["data"] = testImage, ["is_original"] = true
});
using (var json = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Requests.Count == before + 3 &&
        json.RootElement.GetProperty("message").GetProperty("url").GetString() == "http://imagemsg.bssdlbig.kugou.com/test.jpg", "follow chat image chain");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/user/follow/chat", new Dictionary<string, object?> { ["tuid"] = 1, ["msgtype"] = 205, ["url"] = "test" });
    throw new InvalidOperationException("Missing emoji thumbnail was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "follow chat validation");

handler.Responses.Enqueue("{\"status\":1,\"data\":{\"authorization\":\"test-auth\"}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"external_host\":\"bssulbig.kugou.com\",\"upload_id\":\"test-upload\"}}");
handler.Responses.Enqueue("{\"status\":1}");
handler.Responses.Enqueue("{\"status\":1}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"x-bss-filename\":\"test-hash\"}}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
var cloudResult = await client.InvokeRouteAsync("/user/cloud/upload", new Dictionary<string, object?>
{
    ["data"] = new byte[1048577], ["auto_match"] = false
});
using (var json = cloudResult.TryParseJson())
    Check(handler.Requests.Count == before + 6 && handler.Last.Uri.AbsolutePath == "/v1/add_files" &&
        json!.RootElement.GetProperty("uploadInfo").GetProperty("hash").GetString() == "test-hash", "cloud multipart upload");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"authorization\":\"test-auth\"}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"x-bss-hash\":\"existing\"}}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
await client.InvokeRouteAsync("/user/cloud/upload", new Dictionary<string, object?> { ["data"] = new byte[2], ["auto_match"] = false });
Check(handler.Requests.Count == before + 3, "cloud upload deduplication");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"authorization\":\"test-auth\"}}");
handler.Responses.Enqueue("{\"status\":1,\"data\":{\"external_host\":\"untrusted.invalid\",\"upload_id\":\"test-upload\"}}");
before = handler.Requests.Count;
try
{
    await client.InvokeRouteAsync("/user/cloud/upload", new Dictionary<string, object?> { ["data"] = new byte[2], ["auto_match"] = false });
    throw new InvalidOperationException("Untrusted cloud upload host was accepted.");
}
catch (InvalidDataException) { }
Check(handler.Requests.Count == before + 2, "cloud upload host validation");

handler.Responses.Enqueue("src = \"https://xui.ptlogin2.qq.com/xlogin?test=value\"");
handler.Responses.Enqueue("ok");
handler.Responses.Enqueue("fake-qr-image");
handler.SetCookies.Enqueue([]);
handler.SetCookies.Enqueue(["pt_login_sig=test-login; Path=/"]);
handler.SetCookies.Enqueue(["qrsig=test-qrsig; Path=/"]);
var qqQr = await client.InvokeRouteAsync("/login/qq/qr/create");
using (var json = qqQr.TryParseJson())
    Check(json!.RootElement.GetProperty("qrsig").GetString() == "test-qrsig" &&
        json.RootElement.GetProperty("pt_login_sig").GetString() == "test-login", "QQ QR creation");
handler.Responses.Enqueue("ptuiCB('66','0','','0','waiting');");
var qqStatus = await client.InvokeRouteAsync("/login/qq/qr/check", new Dictionary<string, object?>
{
    ["qrsig"] = "test-qrsig", ["ptqrtoken"] = 123, ["pt_login_sig"] = "test-login",
    ["pt_openlogin_data"] = "test%3Dvalue", ["xlogin_url"] = "https://xui.ptlogin2.qq.com/xlogin",
    ["cookie"] = "qrsig=test-qrsig; pt_login_sig=test-login"
});
using (var json = qqStatus.TryParseJson())
    Check(json!.RootElement.GetProperty("status").GetString() == "wait", "QQ QR wait state");
handler.Responses.Enqueue("ptuiCB('0','0','https://untrusted.invalid/?next=step','0','ok');");
try
{
    await client.InvokeRouteAsync("/login/qq/qr/check", new Dictionary<string, object?>
    {
        ["qrsig"] = "test-qrsig", ["ptqrtoken"] = 123, ["pt_login_sig"] = "test-login",
        ["pt_openlogin_data"] = "test%3Dvalue", ["xlogin_url"] = "https://xui.ptlogin2.qq.com/xlogin",
        ["cookie"] = "qrsig=test-qrsig; pt_login_sig=test-login"
    });
    throw new InvalidOperationException("Untrusted QQ redirect was accepted.");
}
catch (InvalidDataException) { }
handler.Responses.Enqueue("ptuiCB('0','0','auth://tauth.qq.com/?openid=test-openid&access_token=test-qq-token','0','ok');");
handler.Responses.Enqueue("{\"status\":0,\"error_code\":20018}");
before = handler.Requests.Count;
await client.InvokeRouteAsync("/login/qq/qr/check", new Dictionary<string, object?>
{
    ["qrsig"] = "test-qrsig", ["ptqrtoken"] = 123, ["pt_login_sig"] = "test-login",
    ["pt_openlogin_data"] = "test%3Dvalue", ["xlogin_url"] = "https://xui.ptlogin2.qq.com/xlogin",
    ["cookie"] = "qrsig=test-qrsig; pt_login_sig=test-login"
});
Check(handler.Requests.Count == before + 2 && handler.Last.Uri.AbsolutePath == "/v6/login_by_openplat",
    "QQ QR success exchanges credentials");

var reportInput = new Dictionary<string, object?>
{
    ["uuid"] = "0123456789abcdef0123456789abcdef", ["mid"] = "test-mid",
    ["userid"] = "42", ["token"] = "test-token", ["mixsongid"] = 123, ["event"] = "end",
    ["duration"] = 30000, ["d_sec"] = 50, ["diff_sec"] = 20
};
handler.Responses.Enqueue("{\"status\":1,\"data\":{}}");
handler.Responses.Enqueue("{\"status\":1}");
before = handler.Requests.Count;
var reportResult = await client.InvokeRouteAsync("/user/listen/report", reportInput);
using (var json = reportResult.TryParseJson())
    Check(handler.Requests.Count == before + 2 && handler.Last.Uri.AbsolutePath == "/v2/get_grade_info" &&
        !json!.RootElement.GetProperty("data").GetProperty("playback_accepted").GetBoolean() &&
        json.RootElement.GetProperty("data").GetProperty("grade_synced").GetBoolean(), "listen report grade after session failure");
before = handler.Requests.Count;
try
{
    reportInput["diff_sec"] = 31;
    await client.InvokeRouteAsync("/user/listen/report", reportInput);
    throw new InvalidOperationException("Excessive listening grade increment was accepted.");
}
catch (ArgumentException) { }
Check(handler.Requests.Count == before, "listen report validation");

await client.InvokeRouteAsync("/discovery/card/tag", new Dictionary<string, object?> { ["tagid"] = "test-tag" });
Check(handler.Last.Uri.AbsolutePath == "/youth/v1/song/tag_card_recommend" &&
    !handler.Last.Query.ContainsKey("card_id"), "tag discovery alias");
await client.InvokeRouteAsync("/get/verify/info", new Dictionary<string, object?> { ["eventid"] = "test-event" });
using (var json = JsonDocument.Parse(handler.Last.Body))
    Check(json.RootElement.GetProperty("rtype").GetInt32() == 1 && json.RootElement.GetProperty("userid").GetInt64() == 42,
        "verification info");
await client.InvokeRouteAsync("/verify/user/info", new Dictionary<string, object?>
{
    ["eventid"] = "test-event", ["verifycode"] = "test-code", ["sid"] = "test%2Bsid", ["edt"] = "test-edt", ["v_type"] = 32
});
using (var json = JsonDocument.Parse(handler.Last.Body))
    Check(handler.Last.Uri.AbsolutePath == "/v4/verify_user_info" && handler.Last.Query["clientver"] == "11510" &&
        json.RootElement.GetProperty("sid").GetString() == "test+sid" &&
        json.RootElement.GetProperty("code").GetString() == "test-code", "verification submit");
await client.InvokeRouteAsync("/sidedt", new Dictionary<string, object?> { ["eventid"] = "test-event", ["v_type"] = 23 });
using (var json = JsonDocument.Parse(handler.Last.Body))
    Check(json.RootElement.GetProperty("sid").GetString()!.Length > 0 && json.RootElement.GetProperty("edt").GetString()!.Length > 0,
        "verification fingerprint");

Console.WriteLine("KuGou SDK protocol tests passed.");

static void CheckTeamSignature(CapturedRequest request)
{
    const string salt = "NVPh5oo715z5DIWAeQlhMDsWXXQV4hwt";
    var values = request.Query;
    var actual = values["signature"];
    values.Remove("signature");
    var input = string.Concat(values.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => $"{item.Key}={item.Value}"));
    var hash = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(salt + input + request.Body + salt));
    Check(actual == Convert.ToHexString(hash).ToLowerInvariant(), "team signature");
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed record CapturedRequest(HttpMethod Method, Uri Uri, string? Router, string? KgTid, string Body)
{
    public Dictionary<string, string> Query => Uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(part => part.Split('=', 2))
        .ToDictionary(part => Uri.UnescapeDataString(part[0]), part => Uri.UnescapeDataString(part.Length == 2 ? part[1] : ""));
}

sealed class CaptureHandler : HttpMessageHandler
{
    public List<CapturedRequest> Requests { get; } = [];
    public Queue<string> Responses { get; } = new();
    public Queue<string[]> SetCookies { get; } = new();
    public CapturedRequest Last => Requests[^1];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new CapturedRequest(request.Method, request.RequestUri!,
            request.Headers.TryGetValues("x-router", out var router) ? router.Single() : null,
            request.Headers.TryGetValues("kg-tid", out var kgTid) ? kgTid.Single() : null,
            request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Responses.Count > 0 ? Responses.Dequeue() : "{\"status\":1,\"data\":{}}")
        };
        if (SetCookies.Count > 0)
            foreach (var cookie in SetCookies.Dequeue()) response.Headers.TryAddWithoutValidation("Set-Cookie", cookie);
        return response;
    }
}
