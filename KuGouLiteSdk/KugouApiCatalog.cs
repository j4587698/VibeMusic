using System.Net;
using System.Text;

namespace KuGou.Lite;

public enum KugouPayloadMode
{
    Query,
    Body,
    Both
}

public sealed record KugouApiDefinition(
    string Route,
    string Description,
    string Method,
    string Upstream,
    string? Router,
    KugouPayloadMode PayloadMode);

public static class KugouApiCatalog
{
    public static IReadOnlyList<KugouApiDefinition> All { get; } = BuildDefinitions();

    private static readonly Lazy<IReadOnlyDictionary<string, KugouApiDefinition>> ByRoute = new(
        () => All.ToDictionary(item => item.Route, StringComparer.OrdinalIgnoreCase));

    public static KugouApiDefinition Get(string route)
    {
        if (ByRoute.Value.TryGetValue(route, out var definition))
        {
            return definition;
        }

        throw new ArgumentOutOfRangeException(nameof(route), route, "Unknown KuGou API route.");
    }

    private static IReadOnlyList<KugouApiDefinition> BuildDefinitions()
    {
        return DefinitionTable
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(line =>
            {
                var parts = line.Split('|');
                return new KugouApiDefinition(
                    parts[0],
                    parts[1],
                    parts[2],
                    parts[3],
                    parts[4] == "-" ? null : parts[4],
                    Enum.Parse<KugouPayloadMode>(parts[5], ignoreCase: true));
            })
            .ToArray();
    }

    private const string DefinitionTable = """
/ai/recommend|AI 推荐|POST|/recommend|songlistairec.kugou.com|Body
/ai/recommend/song|AI 免费听推荐|POST|/concepts/v1/ai/recommend_song|-|Body
/album|专辑信息|POST|http://kmr.service.kugou.com/v1/album|kmr.service.kugou.com|Body
/album/detail|专辑详情|POST|/kmr/v2/albums|openapi.kugou.com|Body
/album/shop|唱片店|GET|/zhuanjidata/v3/album_shop_v2/get_classify_data|-|Query
/album/songs|专辑音乐列表|POST|/v1/album_audio/lite|openapi.kugou.com|Body
/artist/albums|获取歌手专辑|POST|/kmr/v1/author/albums|openapi.kugou.com|Body
/artist/audios|获取歌手单曲|POST|https://openapi.kugou.com/kmr/v1/audio_group/author|openapi.kugou.com|Body
/artist/audios/new|获取歌手单曲新版|GET|https://gateway.kugou.com/openapi/kmr/v2/audio_group/author|-|Query
/artist/detail|歌手详情|POST|/kmr/v3/author|openapi.kugou.com|Body
/artist/follow|关注歌手|POST|/followservice/v3/follow_singer|-|Both
/artist/follow/newsongs|获取关注歌手新歌|POST|/feed/v1/follow/newsong_album_list|-|Both
/artist/honour|歌手荣誉详情|POST|http://h5activity.kugou.com/v1/query_singer_honour_detail|-|Query
/artist/lists|获取歌手列表|GET|/ocean/v6/singer/list|-|Query
/artist/unfollow|取消关注歌手|POST|/followservice/v3/unfollow_singer|-|Both
/artist/videos|获取歌手 MV|GET|https://openapicdn.kugou.com/kmr/v1/author/videos|-|Query
/audio|获取音乐相关信息|POST|http://kmr.service.kugou.com/v1/audio/audio|kmr.service.kugou.com|Body
/audio/match|听歌识曲|POST|/fingerprint.service/v1/music_trackid_mulit|-|Both
/audio/accompany/matching|获取音乐伴奏信息|GET|https://nsongacsing.kugou.com/sing7/accompanywan/json/v2/cdn/optimal_matching_accompany_2_listen.do|-|Query
/audio/ktv/total|获取音乐 K 歌数量|GET|https://acsing.service.kugou.com/sing7/listenguide/json/v2/cdn/listenguide/get_total_opus_num_v02.do|-|Query
/audio/related|获取更多音乐版本|GET|https://listkmrp3cdnretry.kugou.com|-|Query
/blacklist|编辑黑名单|POST|https://relationuser.kugou.com/v1/edit_list_items|-|Body
/blacklist/list|黑名单列表|POST|https://relationuser.kugou.com/v2/get_list_items|-|Body
/brush|刷刷|POST|/genesisapi/v1/newepoch_song_rec/feed|-|Both
/captcha/sent|发送验证码|POST|http://login.user.kugou.com/v7/send_mobile_code|-|Body
/captcha/verify/info|获取验证码信息|POST|/verifyservice/v3/get_verify_info|-|Body
/captcha/verify/submit|提交验证码验证|POST|https://verifyservice.kugou.com/v4/verify_user_info|-|Both
/comment/album|专辑评论|POST|/m.comment.service/v1/cmtlist|-|Query
/comment/album/send|发送专辑评论|POST|/index.php|m.comment.service.kugou.com|Both
/comment/count|歌曲评论数|GET|/index.php|sum.comment.service.kugou.com|Query
/comment/floor|楼层评论|POST|/mcomment/v1/hot_replylist|-|Query
/comment/floor/send|回复评论|POST|/index.php|m.comment.service.kugou.com|Query
/comment/music|歌曲评论|POST|/mcomment/v1/cmtlist|-|Query
/comment/music/classify|歌曲评论-根据分类返回|POST|/mcomment/v1/cmt_classify_list|-|Query
/comment/music/hotword|歌曲评论-根据热词返回|POST|/mcomment/v1/get_hot_word|-|Query
/comment/music/send|发送歌曲评论|POST|/index.php|m.comment.service.kugou.com|Both
/comment/music/del|删除评论|GET|/index.php|m.comment.service.kugou.com|Query
/comment/playlist|歌单评论|POST|/m.comment.service/v1/cmtlist|-|Query
/comment/playlist/send|发送歌单评论|POST|/index.php|m.comment.service.kugou.com|Both
/effects/artist|歌手音效|GET|http://mobilecdngz.kugou.com/api/v3/sound/list|-|Query
/effects/brand|耳机品牌|GET|http://mobilecdngz.kugou.com/api/v5/earphone/get_brand|-|Query
/effects/brand/detail|耳机型号|GET|http://mobilecdngz.kugou.com/api/v5/earphone/get_model|-|Query
/effects/car/brand|汽车品牌|GET|http://mobilecdngz.kugou.com/api/v5/car_sound/get_brand|-|Query
/effects/car/brand/lists|汽车音效|GET|http://mobilecdngz.kugou.com/api/v3/sound/list|-|Query
/effects/match|通用耳机音效|GET|http://mobilecdngz.kugou.com/api/v5/earphone/match|-|Query
/get/mode/info|耳机音效详情|GET|http://mobileservice.kugou.com/api/v5/earphone/get_model_info|-|Query
/get/model|耳机音效列表|GET|/ocean/v6/sound/list|-|Query
/everyday/friend|好友听歌推荐|POST|https://acsing.service.kugou.com/sing7/relation/json/v3/friend_rec_by_using_song_list|-|Both
/everyday/history|历史推荐|POST|/everyday/api/v1/get_history|everydayrec.service.kugou.com|Query
/everyday/recommend|每日推荐|POST|/everyday_song_recommend|everydayrec.service.kugou.com|Query
/everyday/style/recommend|风格推荐|POST|/everydayrec.service/everyday_style_recommend|-|Both
/favorite/count|歌曲收藏数|GET|/count/v1/audio/mget_collect|-|Query
/fm/class|电台|POST|/v1/class_fm_song|fm.service.kugou.com|Body
/fm/image|电台图片|POST|/v1/fm_info|fm.service.kugou.com|Body
/fm/recommend|电台推荐|POST|/v1/rcmd_list|fm.service.kugou.com|Body
/fm/songs|电台音乐列表|POST|/v1/app_song_list_offset|fm.service.kugou.com|Body
/images|歌手和专辑图片|GET|https://expendablekmr.kugou.com/container/v2/image|-|Query
/images/audio|歌手图片|GET|https://expendablekmr.kugou.com/v2/author_image/audio|-|Query
/ip|编辑精选数据|POST|/openapi/v1/ip/{type}|-|Body
/ip/dateil|IP 详情|POST|/openapi/v1/ip|-|Body
/ip/playlist|编辑精选歌单|POST|/ocean/v6/pubsongs/list_info_for_ip|-|Query
/ip/zone|编辑精选专区|GET|/v1/zone/index|yuekucategory.kugou.com|Query
/ip/zone/home|编辑精选专区详情|GET|/v1/zone/home|yuekucategory.kugou.com|Query
/home/discover|首页发现推荐|POST|/homediscoverrec/v1/client/home_discover_rec|-|Both
/kmr/audio/mv|获取歌曲 MV|POST|/kmr/v1/audio/mv|openapi.kugou.com|Body
/krm/audio|获取音乐专辑/歌手信息|POST|/kmr/v2/audio|openapi.kugou.com|Body
/lastest/songs/listen|继续播放信息|POST|/playque/devque/v1/get_latest_songs|-|Body
/login|用户名登录|POST|/v9/login_by_pwd|login.user.kugou.com|Both
/login/cellphone|手机登录|POST|https://loginserviceretry.kugou.com/v7/login_by_verifycode|-|Both
/login/device|获取登录设备|POST|https://userinfoservice.kugou.com/v2/get_dev|-|Both
/login/device/kick|踢出登录设备|GET|/loginservice/v1/dev_logout|-|Body
/login/openplat|开放平台登录|POST|https://api.weixin.qq.com/sns/oauth2/access_token|login.user.kugou.com|Both
/login/qr/check|二维码登录状态|GET|https://login-user.kugou.com/v2/get_userinfo_qrcode|-|Query
/login/qr/create|生成酷狗二维码|GET|local:qrcode|-|Body
/login/qr/key|二维码 key|GET|https://login-user.kugou.com/v2/qrcode|-|Query
/login/token|刷新登录|POST|http://login.user.kugou.com/v5/login_by_token|-|Both
/login/wx/check|微信登录状态|GET|https://long.open.weixin.qq.com/connect/l/qrconnect?f=json&uuid={uuid}|-|Query
/login/wx/create|微信二维码登录|GET|https://api.weixin.qq.com/cgi-bin/token|-|Query
/listen/together/chat|一起听聊天|POST|local:listen-chat|-|Body
/listen/together/discovery|一起听发现|GET|local:listen-discovery|-|Query
/listen/together/music|音乐房间|POST|local:listen-music|-|Body
/listen/together/room|一起听房间|POST|local:listen-room|-|Body
/listen/together/study|自习室|POST|local:listen-study|-|Body
/mv/collect|收藏MV|POST|https://collectservice.kugou.com/v1/collect|-|Body
/mv/collect/del|取消收藏MV|POST|https://collectservice.kugou.com/v1/cancel_collect|-|Body
/playlist/share/official|分享歌单|GET|http://t.service.kugou.com/app|-|Query
/user/visitors|用户访客|POST|http://usercenter.kugou.com/v2/get_visitors|-|Body
/import/playlist|导入歌单|POST|local:import-playlist|-|Body
/discovery/card/channel|发现频道卡片|POST|local:card-channel|-|Body
/discovery/card/lab|发现实验室卡片|GET|local:card-lab|-|Query
/discovery/card/longaudio|发现长音频卡片|POST|local:card-longaudio|-|Body
/discovery/card/single|发现单卡片|POST|local:card-single|-|Body
/discovery/card/recommend|发现卡片推荐|POST|local:card-recommend|-|Body
/login/qr/authorize|授权扫码登录|POST|local:qr-authorize|-|Body
/album/dycover|专辑动态封面|GET|local:album-dycover|-|Query
/user/cloud/del|删除云盘歌曲|POST|local:cloud-del|-|Body
/user/cloud/match|匹配云盘歌曲|POST|local:cloud-match|-|Body
/playlist/pic/upload|上传歌单封面|POST|local:playlist-pic-upload|-|Body
/user/update/avatar|更新用户头像|POST|local:user-avatar|-|Body
/login/qq|QQ登录|POST|local:qq-login|-|Body
/user/follow/chat|用户私信|POST|local:follow-chat|-|Body
/user/cloud/upload|上传云盘歌曲|POST|local:cloud-upload|-|Body
/login/qq/qr/create|QQ登录二维码|GET|local:qq-qr-create|-|Query
/login/qq/qr/check|检查QQ二维码|GET|local:qq-qr-check|-|Query
/user/listen/report|听歌播放上报|POST|local:listen-report|-|Body
/discovery/card/tag|发现曲风卡片|POST|local:card-tag|-|Body
/get/verify/info|获取验证信息|POST|/verifyservice/v3/get_verify_info|-|Body
/verify/user/info|验证用户信息|POST|https://verifyservice.kugou.com/v4/verify_user_info|-|Body
/sidedt|生成验证指纹并提交|POST|local:sidedt|-|Body
/longaudio/album/audios|听书专辑音乐列表|POST|/longaudio/v2/album_audios|openapi.kugou.com|Body
/longaudio/album/detail|听书专辑详情|POST|/openapi/v2/broadcast|-|Body
/longaudio/album/list|听书分类专辑|GET|/longaudio/v1/album/list|-|Query
/longaudio/daily/recommend|听书每日推荐|POST|/longaudio/v1/home_new/daily_recommend|-|Query
/longaudio/rank/recommend|听书排行榜推荐|GET|/longaudio/v1/home_new/rank_card_recommend|-|Query
/longaudio/search|听书搜索|GET|/complexsearch/v4/search/song|-|Query
/longaudio/tag/list|听书分类标签|GET|/v3/list_audiobook_tags|longaudio.kugou.com|Query
/longaudio/vip/recommend|听书 VIP 推荐|POST|/longaudio/v1/home_new/vip_select_recommend|-|Both
/longaudio/week/recommend|听书每周推荐|POST|/longaudio/v1/home_new/week_new_albums_recommend|-|Both
/lyric|获取歌词|GET|https://lyrics.kugou.com/download|-|Query
/pc/diantai|banner|POST|https://adservice.kugou.com/v3/pc_diantai|-|Body
/personal/fm|私人 FM|POST|/v2/personal_recommend|persnfm.service.kugou.com|Body
/playhistory/upload|提交听歌历史|POST|/playhistory/v1/upload_songs|-|Both
/playlist/add|收藏歌单/新建歌单|POST|/cloudlist.service/v5/add_list|-|Both
/playlist/del|取消收藏歌单/删除歌单|POST|/cloudlist.service/v3/delete_list|-|Body
/playlist/detail|获取歌单详情|POST|/v3/get_list_info|pubsongs.kugou.com|Body
/playlist/effect|音效歌单|POST|/pubsongs/v1/get_sound_effect_list|-|Body
/playlist/pic|修改歌单封面|POST|/v1/modify_list_pic|cloudlist.service.kugou.com|Body
/playlist/similar|相似歌单|POST|/pubsongs/v1/kmr_get_similar_lists|-|Body
/playlist/sort|歌单排序|POST|/v1/modify_list_sort|cloudlist.service.kugou.com|Body
/playlist/tags|歌单分类|POST|/pubsongs/v1/get_tags_by_type|-|Body
/playlist/track/all|获取歌单所有歌曲|GET|/pubsongs/v2/get_other_list_file_nofilt|pubsongscdn.kugou.com|Query
/playlist/track/all/new|获取歌单所有歌曲新版|POST|/v4/get_list_all_file_v3|cloudlist.service.kugou.com|Body
/playlist/tracks/add|对歌单添加歌曲|POST|/cloudlist.service/v6/add_song|-|Both
/playlist/tracks/del|对歌单删除歌曲|POST|/v4/delete_songs|cloudlist.service.kugou.com|Body
/playlist/tracks/sort|歌单歌曲排序|POST|/v1/modify_song_sort|cloudlist.service.kugou.com|Body
/playlist/update|修改歌单信息|POST|/v1/modify_list|cloudlist.service.kugou.com|Body
/privilege/lite|获取音乐详情|POST|/v2/get_res_privilege/lite|media.store.kugou.com|Body
/rank/audio|排行榜歌曲列表|POST|/openapi/kmr/v2/rank/audio|-|Body
/rank/info|排行榜信息|GET|/ocean/v6/rank/info|-|Query
/rank/list|排行列表|GET|/ocean/v6/rank/list|-|Query
/rank/top|排行榜推荐列表|GET|/mobileservice/api/v5/rank/rec_rank_list|-|Query
/rank/vol|排行榜往期列表|GET|/ocean/v6/rank/vol|-|Query
/recommend/songs|每日推荐歌曲|POST|/everyday_song_recommend|everydayrec.service.kugou.com|Body
/register/dev|dfid 获取|POST|https://userservice.kugou.com/risk/v3/r_register_dev|-|Both
/scene/audio/list|场景音乐音乐列表|POST|/scene/v1/scene/audio_list|-|Both
/scene/collection/list|场景音乐歌单列表|POST|/scene/v1/distribution/collection_list|-|Body
/scene/lists|场景音乐列表|GET|/scene/v1/scene/list|-|Query
/scene/lists/v2|场景音乐讨论区|POST|/scene/v1/scene/list_v2|-|Both
/scene/module|场景音乐详情|POST|/scene/v1/scene/module|-|Query
/scene/module/info|场景音乐模块 Tag|GET|/scene/v1/scene/module_info|-|Query
/scene/music|场景音乐推荐|POST|/genesisapi/v1/scene_music/rec_music|-|Both
/scene/video/list|场景音乐视频列表|POST|/scene/v1/distribution/video_list|-|Body
/search|搜索|GET|/v2/search/song|complexsearch.kugou.com|Query
/search/complex|综合搜索|GET|https://complexsearch.kugou.com/v6/search/complex|-|Query
/search/default|默认搜索关键词|POST|/searchnofocus/v1/search_no_focus_word|-|Both
/search/hot|热搜列表|GET|/api/v3/search/hot_tab|msearch.kugou.com|Query
/search/lyric|歌词搜索|GET|https://lyrics.kugou.com/v1/search|-|Query
/search/mixed|混合搜索|GET|/v3/search/mixed|complexsearch.kugou.com|Query
/search/suggest|搜索建议|GET|/v2/getSearchTip|searchtip.kugou.com|Query
/server/now|获取服务器时间|POST|/v1/server_now|usercenter.kugou.com|Both
/sheet/detail|曲谱详情|GET|/opern/v1/detail/info|-|Query
/sheet/collection|曲谱首页配置|GET|/miniyueku/v1/opern_square/get_home_module_config|-|Query
/sheet/explore|曲谱推荐|POST|/opern/v1/home/get_rec_opern|-|Both
/sheet/rank|曲谱排行榜|POST|/opern/v1/home/get_rank_opern|-|Query
/sheet/song|单曲曲谱|GET|/opern/v1/detail/song_info|-|Query
/sheet/tags|曲谱标签|GET|/opern/v1/home/get_tags|-|Query
/singer/list|歌手列表|GET|/ocean/v6/singer/list|-|Query
/song/climax|获取歌曲高潮部分|GET|https://expendablekmrcdn.kugou.com/v1/audio_climax/audio|-|Both
/song/auth|获取歌曲播放授权|GET|http://gateway.kugou.com/v1/authorization|trackercdngz.kugou.com|Query
/song/barrage|歌曲弹幕|GET|/index.php|m.comment.service.kugou.com|Query
/song/barrage/send|发送歌曲弹幕|POST|/index.php|m.comment.service.kugou.com|Both
/song/ranking|歌曲成绩单|GET|/grow/v1/song_ranking/play_page/ranking_info|-|Query
/song/ranking/filter|歌曲成绩单详情|GET|/grow/v1/song_ranking/unlock/v2/ranking_filter|-|Query
/song/url|获取音乐 URL|GET|/v5/url|trackercdn.kugou.com|Query
/song/url/new|获取音乐 URL 新版|POST|https://gateway.kugou.com/v6/priv_url|tracker.kugou.com|Body
/song/url/auth|获取授权播放地址|GET|/tracker/v5/url|-|Query
/song/url/auth/merge|获取授权并播放|GET|local:auth-merge|-|Query
/team/history|历史组队信息|GET|/youth/v1/ut/get_team_record|-|Query
/team/join|加入队伍|POST|/youth/v1/ut/join_team|-|Both
/team/my|创建队伍|POST|/youth/v1/ut/create_team|-|Both
/team/my/info|我的队伍信息|GET|/youth/v1/ut/get_my_team_info|-|Query
/team/my/status|我的组队状态|GET|/youth/v1/ut/get_user_status|-|Query
/team/period/info|本期活动状态|GET|/youth/v1/ut/get_period_info|-|Query
/theme/music|获取主题音乐|POST|/everydayrec.service/v1/mul_theme_category_recommend|-|Body
/theme/music/detail|获取主题音乐详情|POST|/everydayrec.service/v1/theme_category_recommend|-|Body
/theme/playlist|主题歌单|POST|/v2/getthemelist|everydayrec.service.kugou.com|Body
/theme/playlist/track|获取主题歌单所有歌曲|POST|/v2/gettheme_songidlist|everydayrec.service.kugou.com|Body
/top/album|新碟上架|POST|/musicadservice/v1/mobile_newalbum_sp|-|Body
/top/card|歌曲推荐|POST|/singlecardrec.service/v1/single_card_recommend|-|Both
/top/card/youth|歌曲推荐概念版|POST|youth/v1/song/single_card_recommend|-|Both
/top/card/youth/tag|曲风盲盒·随机心动|POST|/youth/v1/song/tag_card_recommend|-|Both
/top/ip|编辑精选|POST|http://musicadservice.kugou.com/v1/daily_recommend|-|Both
/top/playlist|歌单|POST|/v2/special_recommend|specialrec.service.kugou.com|Body
/top/song|新歌速递|POST|/musicadservice/container/v1/newsong_publish|-|Body
/user/cloud|用户云盘|POST|https://mcloudservice.kugou.com/v1/get_list|-|Both
/user/cloud/url|用户云盘音乐 URL|GET|/bsstrackercdngz/v2/query_musicclound_url|-|Query
/user/batch/union/vipinfo|批量会员信息|POST|https://kugouvip.kugou.com/v2/batch_union_vipinfo|-|Body
/user/detail|用户额外信息|POST|/v3/get_my_info|usercenter.kugou.com|Both
/user/fans|用户粉丝|POST|https://relationuser.kugou.com/v2/fans_list|-|Body
/user/follow|用户关注歌手|POST|/v4/follow_list|relationuser.kugou.com|Both
/user/follow/add|关注用户|POST|/v2/follow|relation.user.kugou.com|Body
/user/follow/del|取消关注用户|POST|/v1/unfollow|relationuser.kugou.com|Body
/user/follow/message|关注歌手消息|GET|/msg.mobile/v3/msgtag/history|-|Query
/user/friends|用户好友|POST|https://relationuser.kugou.com/v1/friends_list|-|Body
/user/grade/info|用户听歌等级|POST|http://userinfo.user.kugou.com/v2/get_grade_info|-|Body
/user/history|用户最近听歌历史|POST|/playhistory/v1/get_songs|-|Body
/user/info|我的详细信息|POST|http://relation.user.kugou.com/v1/get_my_userinfo|-|Body
/user/listen|用户听歌历史排行|POST|https://listenservice.kugou.com/v2/get_list|-|Both
/user/playlist|用户歌单|POST|/v7/get_all_list|cloudlist.service.kugou.com|Both
/user/preference|获取听歌偏好|POST|/userpreferservice/v1/get_user_conf|-|Body
/user/preference/update|更新听歌偏好|POST|/userpreferservice/v1/update_user_conf|-|Body
/user/purchased/albums|已购专辑|POST|/openapi/v1/copyright/get_album_goods|-|Body
/user/purchased/songs|已购单曲|POST|/openapi/copyright/v1/audio/get_goods|-|Body
/user/update|修改用户资料|POST|http://update.user.kugou.com/v1/update_userinfo|-|Body
/user/verify|获取用户播放授权|GET|http://gateway.kugou.com/v1/user_verify|trackercdngz.kugou.com|Query
/user/video/collect|用户收藏视频|POST|/collectservice/v2/collect_list_mixvideo|-|Both
/user/video/love|用户喜欢视频|GET|/m.comment.service/v1/get_user_like_video|-|Query
/user/vip/detail|用户 VIP 信息|GET|https://kugouvip.kugou.com/v1/get_union_vip|-|Query
/video/detail|视频详情|POST|/v1/video|kmr.service.kugou.com|Body
/video/barrage|视频弹幕|GET|/index.php|m.comment.service.kugou.com|Query
/video/barrage/send|发送视频弹幕|GET|/index.php|m.comment.service.kugou.com|Query
/video/privilege|视频相关信息|POST|/v1/get_video_privilege|media.store.kugou.com|Body
/video/url|视频 URL|GET|https://m.kugou.com/app/i/mv.php|-|Query
/youth/channel/all|频道-获取用户所有频道|GET|/youth/v2/channel/channel_all_list|-|Query
/youth/channel/amway|频道安利|GET|/youth/api/amway/v2/index|-|Query
/youth/channel/detail|频道详情|POST|/youth/api/channel/v1/channel_list_by_id|-|Body
/youth/channel/similar|相似频道|POST|/youth/v1/channel/get_friendly_channel|-|Both
/youth/channel/song|频道音乐故事|GET|/youth/api/channel/v1/channel_get_song_audit_passed|-|Query
/youth/channel/song/detail|频道音乐故事详情|GET|/youth/v2/post/get_song_detail|-|Query
/youth/channel/song/list|频道歌曲列表|GET|https://youth.kugou.com/api/channel/v1/channel_get_song_list|-|Query
/youth/channel/sub|频道订阅|POST|/youth/v1/channel_subscribe|-|Query
/youth/day/vip|领取一天 VIP|POST|/youth/v1/recharge/receive_vip_listen_song|-|Query
/youth/day/vip/upgrade|升级概念版 VIP|POST|/youth/v1/listen_song/upgrade_vip_reward|-|Query
/youth/dynamic|动态|GET|/youth/v3/user/get_dynamic|-|Query
/youth/dynamic/recent|动态-最常访问|GET|/youth/v3/user/recent_dynamic|-|Query
/youth/listen/song|听歌领取 VIP|POST|/youth/v2/report/listen_song|-|Both
/youth/month/vip/record|当月已领取 VIP 天数|GET|/youth/v1/activity/get_month_vip_record|-|Query
/youth/union/vip|已领取 VIP 状态|GET|https://kugouvip.kugou.com/v1/get_union_vip|-|Query
/youth/user/song|用户公开音乐|GET|/youth/v1/get_user_song_public|-|Query
/youth/vip|领取 VIP|POST|/youth/v1/ad/play_report|-|Body
/yueku|乐库|GET|/v1/yueku/recommend_v2|service.mobile.kugou.com|Query
/yueku/banner|乐库 banner|POST|/ads.gateway/v3/listen_banner|-|Body
/yueku/fm|乐库电台|GET|/v1/time_fm_info|fm.service.kugou.com|Query
""";
}

public sealed partial class KugouLiteClient
{
    public Task<KugouResponse> InvokeRouteAsync(
        string route,
        IDictionary<string, object?>? parameters = null,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeApiAsync(KugouApiCatalog.Get(route), parameters, body, cancellationToken);
    }

    public Task<KugouResponse> InvokeApiAsync(
        KugouApiDefinition definition,
        IDictionary<string, object?>? parameters = null,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        var values = parameters is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(parameters, StringComparer.Ordinal);

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesExtendedUserRoute(definition.Route))
        {
            return InvokeExtendedUserRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesArtistFollowRoute(definition.Route))
        {
            return InvokeArtistFollowRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/artist/albums", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeArtistAlbumsRouteAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/user/follow", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeFollowedArtistsRouteAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesCloudMutationRoute(definition.Route))
        {
            return InvokeCloudMutationRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesPlaybackAuthorizationRoute(definition.Route))
        {
            return InvokePlaybackAuthorizationRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesTeamRoute(definition.Route))
        {
            return InvokeTeamRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesBlacklistRoute(definition.Route))
        {
            return InvokeBlacklistRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesDiscoveryRoute(definition.Route))
        {
            return InvokeDiscoveryRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesCommentMutationRoute(definition.Route))
        {
            return InvokeCommentMutationRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesListenTogetherRoute(definition.Route))
        {
            return InvokeListenTogetherRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesMiscellaneousRoute(definition.Route))
        {
            return InvokeMiscellaneousRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/import/playlist", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeImportPlaylistRouteAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesDiscoveryCardRoute(definition.Route))
        {
            return InvokeDiscoveryCardRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/login/qr/authorize", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeQrAuthorizationAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/album/dycover", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeAlbumDynamicCoverAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesCloudFileRoute(definition.Route))
        {
            return InvokeCloudFileRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/user/cloud", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeUserCloudListAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesImageUploadRoute(definition.Route))
        {
            return InvokeImageUploadRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/login/qq", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeQqLoginAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/user/follow/chat", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeFollowChatAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesQqQrRoute(definition.Route))
        {
            return InvokeQqQrRouteAsync(definition.Route, values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            definition.Route.Equals("/user/listen/report", StringComparison.OrdinalIgnoreCase))
        {
            return InvokeListenReportAsync(values, cancellationToken);
        }

        if (body is null && !values.ContainsKey("__body") && !values.ContainsKey("__upstreamPath") &&
            UsesVerificationRoute(definition.Route))
        {
            return InvokeVerificationRouteAsync(definition.Route, values, cancellationToken);
        }

        if (definition.Upstream == "local:qrcode")
        {
            return Task.FromResult(CreateLocalQrCodeResponse(values));
        }

        var isVideoUrlRoute = definition.Route.Equals("/video/url", StringComparison.OrdinalIgnoreCase);
        if (isVideoUrlRoute)
        {
            values.TryAdd("cmd", 100);
            values.TryAdd("ext", "mp4");
            values.TryAdd("ismp3", 1);
        }

        var explicitUpstream = TakeControlValue(values, "__upstreamPath");
        var upstream = explicitUpstream ?? definition.Upstream;
        var methodName = TakeControlValue(values, "__method") ?? definition.Method;
        var explicitBody = TakeControlObject(values, "__body");
        if (explicitBody.found)
        {
            body = explicitBody.value;
        }

        var isKmrAudioMvRoute = definition.Route.Equals("/kmr/audio/mv", StringComparison.OrdinalIgnoreCase);
        if (isKmrAudioMvRoute && !explicitBody.found && body is null)
        {
            body = BuildKmrAudioMvBody(values);
        }

        if (explicitUpstream is null && definition.Route.Equals("/search", StringComparison.OrdinalIgnoreCase))
        {
            upstream = ApplySearchRouteDefaults(values);
        }

        if (explicitUpstream is null && definition.Route.Equals("/youth/channel/sub", StringComparison.OrdinalIgnoreCase))
        {
            var subscribe = !string.Equals(TakeControlValue(values, "t"), "0", StringComparison.Ordinal);
            upstream = subscribe ? "/youth/v1/channel_subscribe" : "/youth/v1/channel_un_subscribe";
            methodName = subscribe ? "POST" : "DELETE";
        }

        ApplyExtendedQueryDefaults(definition.Route, values);
        var clearEffectDefaults = ApplyEffectRouteDefaults(definition.Route, values);

        var request = new KugouRequest
        {
            Method = ToHttpMethod(methodName, definition.PayloadMode),
            Path = ResolveUpstreamPath(upstream, values),
            Body = body,
            EncryptType = KugouEncryptType.Android,
            ClearDefaultParams = clearEffectDefaults
        };

        if (definition.Route.Equals("/sheet/collection", StringComparison.OrdinalIgnoreCase))
            request.EncryptType = KugouEncryptType.Web;
        if (definition.Route.Equals("/artist/audios/new", StringComparison.OrdinalIgnoreCase))
            request.Headers["kg-tid"] = "36";

        if (definition.Router is not null)
        {
            request.Headers["x-router"] = definition.Router;
        }

        if (isKmrAudioMvRoute)
        {
            request.Headers["kg-tid"] = "255";
        }

        if (bool.TryParse(TakeControlValue(values, "__clearDefaultParams"), out var clearDefaultParams))
        {
            request.ClearDefaultParams = clearDefaultParams;
        }

        if (bool.TryParse(TakeControlValue(values, "__notSignature"), out var notSignature))
        {
            request.NotSignature = notSignature;
        }

        var encryptType = TakeControlValue(values, "__encryptType");
        if (!string.IsNullOrWhiteSpace(encryptType) && Enum.TryParse<KugouEncryptType>(encryptType, ignoreCase: true, out var parsedEncryptType))
        {
            request.EncryptType = parsedEncryptType;
        }

        if (isVideoUrlRoute)
        {
            request.ClearDefaultParams = true;
            request.NotSignature = true;
        }

        foreach (var header in ExtractPrefixed(values, "header:"))
        {
            request.Headers[header.Key] = KugouCrypto.FormatValueForQuery(header.Value);
        }

        foreach (var cookie in ExtractPrefixed(values, "cookie:"))
        {
            request.Cookies[cookie.Key] = KugouCrypto.FormatValueForQuery(cookie.Value);
        }

        ApplyPayload(definition.PayloadMode, request, values, body is not null);
        return SendAsync(request, cancellationToken);
    }

    private static Dictionary<string, object?> BuildKmrAudioMvBody(Dictionary<string, object?> values)
    {
        var albumAudioIds = TakeControlValue(values, "album_audio_id");
        var fields = TakeControlValue(values, "fields");
        var data = (albumAudioIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(id => new Dictionary<string, object?> { ["album_audio_id"] = id })
            .ToArray();

        var body = new Dictionary<string, object?> { ["data"] = data };
        if (!string.IsNullOrWhiteSpace(fields))
        {
            body["fields"] = fields;
        }

        return body;
    }

    private static void ApplyExtendedQueryDefaults(string route, Dictionary<string, object?> values)
    {
        switch (route.ToLowerInvariant())
        {
            case "/user/cloud/url":
                var cloudHash = (TakeControlValue(values, "hash") ?? "").Trim().ToLowerInvariant();
                if (cloudHash.Length == 0)
                    throw new ArgumentException("A cloud file hash is required.", nameof(values));
                values["hash"] = cloudHash;
                values["ssa_flag"] = "is_fromtrack";
                values["version"] = "20102";
                values["ssl"] = 0;
                values.TryAdd("album_audio_id", 0);
                values.TryAdd("audio_id", 0);
                values["pid"] = 20026;
                values["kv_id"] = 2;
                values["key"] = KugouCrypto.SignCloudKey(cloudHash, 20026);
                values["bucket"] = "musicclound";
                values.TryAdd("name", "");
                values["with_res_tag"] = 0;
                break;
            case "/artist/audios/new":
                var author = TakeControlObject(values, "id");
                if (author.found) values["author_id"] = author.value;
                var sort = TakeControlValue(values, "sort");
                values["sort"] = sort == "hot" ? 1 : 2;
                values.TryAdd("area_code", "all");
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                values.TryAdd("replace_api_version", 1);
                values.TryAdd("mvdata_need", 1);
                values.TryAdd("show_audio_honor", 1);
                values.TryAdd("show_audio_tag", 1);
                values.TryAdd("replace_need", 1);
                break;
            case "/sheet/collection":
                values.TryAdd("srcappid", KugouConstants.SourceAppId);
                values.TryAdd("position", 2);
                break;
            case "/youth/channel/song/list":
                values.TryAdd("pagesize", 20);
                values.TryAdd("page", 1);
                values.TryAdd("types", 2);
                values.TryAdd("is_filter", 0);
                values.TryAdd("apiver", 3);
                break;
        }
    }

    private static bool ApplyEffectRouteDefaults(string route, Dictionary<string, object?> values)
    {
        switch (route.ToLowerInvariant())
        {
            case "/effects/artist":
            case "/effects/car/brand/lists":
                values.TryAdd("plat", 2);
                values.TryAdd("version", 12460);
                values.TryAdd("apiver", 2);
                values.TryAdd("sort", 1);
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                values.TryAdd("classify", route.Equals("/effects/artist", StringComparison.OrdinalIgnoreCase) ? 1 : 5);
                if (route.Equals("/effects/car/brand/lists", StringComparison.OrdinalIgnoreCase))
                    values.TryAdd("rel_id", 0);
                return true;
            case "/effects/brand":
                values.TryAdd("sort", 1);
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                return true;
            case "/effects/brand/detail":
                values.TryAdd("brand_id", 0);
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                return true;
            case "/effects/car/brand":
                return true;
            case "/effects/match":
                values.TryAdd("plat", 2);
                values.TryAdd("version", 12460);
                return true;
            case "/get/mode/info":
                values.TryAdd("model_id", 0);
                values.TryAdd("req_src", "collection");
                values.TryAdd("earphone_vip", 1);
                values.TryAdd("sound_ver", 2);
                values.TryAdd("key", KugouCrypto.SignParamsKey(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                return false;
            case "/get/model":
                values.TryAdd("super_vip", 1);
                values.TryAdd("sound_ver", 2);
                values.TryAdd("page", 1);
                values.TryAdd("pagesize", 30);
                values.TryAdd("apiver", 3);
                values.TryAdd("classify", "2,3");
                values.TryAdd("plat", 2);
                values.TryAdd("privilege", 1);
                values.TryAdd("sort", 2);
                return false;
            default:
                return false;
        }
    }

    private static string ApplySearchRouteDefaults(Dictionary<string, object?> values)
    {
        var rawType = (TakeControlValue(values, "type") ?? "song").ToLowerInvariant();
        var type = rawType switch
        {
            "special" or "lyric" or "song" or "album" or "author" or "mv" => rawType,
            _ => "song"
        };

        var keywords = TakeControlValue(values, "keywords");
        if (!string.IsNullOrWhiteSpace(keywords) && !values.ContainsKey("keyword"))
        {
            values["keyword"] = keywords;
        }

        values.TryAdd("keyword", string.Empty);
        values.TryAdd("page", 1);
        values.TryAdd("pagesize", type == "album" ? 20 : 30);
        values.TryAdd("iscorrection", 1);
        values.TryAdd("platform", "AndroidFilter");
        if (type == "song")
        {
            values.TryAdd("privilegefilter", 0);
            values.TryAdd("area_code", 1);
            values.TryAdd("dopicfull", 1);
            values.TryAdd("clientver", 201);
        }
        else if (type == "album")
        {
            values.TryAdd("category", "1");
            values["sorttype"] = TakeControlValue(values, "sorttype") == "1" ? 1 : 0;
            values["searchsong"] = TakeControlValue(values, "searchsong") == "1" ? 1 : 0;
            values.TryAdd("clientver", 201);
        }
        else
        {
            values.TryAdd("albumhide", 0);
            values.TryAdd("nocollect", 0);
        }

        var version = type == "song" ? "v2" : "v1";
        return $"/{version}/search/{type}";
    }

    private static void ApplyPayload(KugouPayloadMode mode, KugouRequest request, Dictionary<string, object?> values, bool hasExplicitBody)
    {
        if (request.Method == HttpMethod.Get || request.Method.Method.Equals("DELETE", StringComparison.OrdinalIgnoreCase))
        {
            Copy(values, request.Params);
            if (hasExplicitBody)
            {
                return;
            }

            return;
        }

        switch (mode)
        {
            case KugouPayloadMode.Query:
                Copy(values, request.Params);
                break;
            case KugouPayloadMode.Both:
                Copy(values, request.Params);
                if (!hasExplicitBody)
                {
                    request.Body = new Dictionary<string, object?>(values, StringComparer.Ordinal);
                }

                break;
            case KugouPayloadMode.Body:
            default:
                if (!hasExplicitBody)
                {
                    request.Body = new Dictionary<string, object?>(values, StringComparer.Ordinal);
                }

                break;
        }
    }

    private static string ResolveUpstreamPath(string upstream, IDictionary<string, object?> values)
    {
        if (upstream.Contains("{type}", StringComparison.Ordinal) && !values.ContainsKey("type"))
        {
            values["type"] = "audios";
        }

        foreach (var item in values)
        {
            upstream = upstream.Replace("{" + item.Key + "}", Uri.EscapeDataString(KugouCrypto.FormatValueForQuery(item.Value)), StringComparison.Ordinal);
        }

        return upstream;
    }

    private static HttpMethod ToHttpMethod(string method, KugouPayloadMode mode)
    {
        if (string.IsNullOrWhiteSpace(method) || method == "-")
        {
            return mode == KugouPayloadMode.Body ? HttpMethod.Post : HttpMethod.Get;
        }

        return method.ToUpperInvariant() switch
        {
            "POST" => HttpMethod.Post,
            "PUT" => HttpMethod.Put,
            "DELETE" => HttpMethod.Delete,
            "PATCH" => HttpMethod.Patch,
            _ => HttpMethod.Get
        };
    }

    private static string? TakeControlValue(Dictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var value))
        {
            return null;
        }

        values.Remove(key);
        return value is null ? null : KugouCrypto.FormatValueForQuery(value);
    }

    private static (bool found, object? value) TakeControlObject(Dictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var value))
        {
            return (false, null);
        }

        values.Remove(key);
        return (true, value);
    }

    private static Dictionary<string, object?> ExtractPrefixed(Dictionary<string, object?> values, string prefix)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var key in values.Keys.Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            result[key[prefix.Length..]] = values[key];
            values.Remove(key);
        }

        return result;
    }

    private static KugouResponse CreateLocalQrCodeResponse(IDictionary<string, object?> values)
    {
        var key = values.TryGetValue("key", out var keyValue) ? KugouCrypto.FormatValueForQuery(keyValue) : string.Empty;
        var url = $"https://h5.kugou.com/apps/loginQRCode/html/index.html?qrcode={Uri.EscapeDataString(key)}";
        var body = KugouCrypto.ToJson(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["code"] = 200,
            ["status"] = 200,
            ["data"] = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["url"] = url,
                ["base64"] = string.Empty
            }
        });

        return new KugouResponse(HttpStatusCode.OK, Encoding.UTF8.GetBytes(body), Array.Empty<string>(), new Dictionary<string, string>());
    }
}
