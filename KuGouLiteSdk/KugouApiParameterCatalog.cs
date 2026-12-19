using System.Text.Json;
using System.Text.Json.Serialization;

namespace KuGou.Lite;

public sealed record KugouParameterDefinition(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("desc")] string Description);

public sealed record KugouApiParameterInfo(
    [property: JsonPropertyName("route")] string Route,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("required")] IReadOnlyList<KugouParameterDefinition> Required,
    [property: JsonPropertyName("optional")] IReadOnlyList<KugouParameterDefinition> Optional);

public static class KugouApiParameterCatalog
{
    public static IReadOnlyList<KugouApiParameterInfo> All { get; } =
    JsonSerializer.Deserialize(ParameterJson, KugouJsonSerializerContext.Default.KugouApiParameterInfoArray)!;

    private static readonly Lazy<IReadOnlyDictionary<string, KugouApiParameterInfo>> ByRoute = new(
        () => All
            .GroupBy(item => item.Route.Split('?', 2)[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase));

    public static KugouApiParameterInfo? Find(string route)
    {
        return ByRoute.Value.TryGetValue(route.Split('?', 2)[0], out var info) ? info : null;
    }

    private const string ParameterJson = """"
[
  {
    "route": "/login/cellphone",
    "title": "1.手机登录",
    "required": [
      {
        "name": "mobile",
        "desc": "手机号码"
      },
      {
        "name": "code",
        "desc": "验证码，使用 [`/captcha/sent`](#发送验证码)接口传入手机号获取验证码,调用此接口传入验证码,可使用验证码登录"
      }
    ],
    "optional": [
      {
        "name": "userid",
        "desc": "用户 id,当用户存在多个账户是时，必须加上需要登录的用户 id"
      }
    ]
  },
  {
    "route": "/login",
    "title": "2. 用户名登录(该登录可能需要验证，不推荐使用)",
    "required": [
      {
        "name": "username",
        "desc": "用户名"
      },
      {
        "name": "password",
        "desc": "密码"
      }
    ],
    "optional": [
      {
        "name": "code",
        "desc": "密码登录所需的验证码（如有）"
      }
    ]
  },
  {
    "route": "/login/openplat",
    "title": "3. 开放接口登录(目前仅支持微信登录)",
    "required": [
      {
        "name": "code",
        "desc": "由微信扫码成功后生成"
      }
    ],
    "optional": []
  },
  {
    "route": "/login/qr/key",
    "title": "1.二维码 key 生成接口",
    "required": [],
    "optional": []
  },
  {
    "route": "/login/qr/create",
    "title": "2.二维码生成接口",
    "required": [
      {
        "name": "key",
        "desc": ",由第一个接口生成"
      }
    ],
    "optional": [
      {
        "name": "qrimg",
        "desc": "传入后会额外返回二维码图片 base64 编码"
      }
    ]
  },
  {
    "route": "/login/qr/check",
    "title": "2.二维码检测扫码状态接口",
    "required": [
      {
        "name": "key",
        "desc": ",由第一个接口生成"
      }
    ],
    "optional": []
  },
  {
    "route": "/login/wx/create",
    "title": "1. 二维码生成接口",
    "required": [],
    "optional": []
  },
  {
    "route": "/login/wx/check",
    "title": "2.二维码检测扫码状态接口",
    "required": [
      {
        "name": "uuid",
        "desc": "由第一个接口生成"
      }
    ],
    "optional": [
      {
        "name": "timestamp",
        "desc": "建议传递，否则由于缓存会导致延迟"
      }
    ]
  },
  {
    "route": "/login/token",
    "title": "刷新登录",
    "required": [],
    "optional": [
      {
        "name": "token",
        "desc": "登录后获取的 token"
      },
      {
        "name": "userid",
        "desc": "用户 id"
      }
    ]
  },
  {
    "route": "/captcha/sent",
    "title": "发送验证码",
    "required": [
      {
        "name": "mobile",
        "desc": "手机号码"
      }
    ],
    "optional": []
  },
  {
    "route": "/register/dev",
    "title": "dfid 获取",
    "required": [],
    "optional": []
  },
  {
    "route": "/user/detail",
    "title": "获取用户额外信息",
    "required": [],
    "optional": []
  },
  {
    "route": "/user/vip/detail",
    "title": "获取用户 vip 信息",
    "required": [],
    "optional": []
  },
  {
    "route": "/user/playlist",
    "title": "获取用户歌单",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/user/follow",
    "title": "获取用户关注歌手",
    "required": [],
    "optional": []
  },
  {
    "route": "/user/follow/message",
    "title": "获取关注歌手消息",
    "required": [],
    "optional": []
  },
  {
    "route": "/user/cloud",
    "title": "获取用户云盘",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/user/cloud/url",
    "title": "获取用户云盘音乐 URL",
    "required": [
      {
        "name": "hash",
        "desc": "音乐 hash"
      }
    ],
    "optional": [
      {
        "name": "album_id",
        "desc": "专辑 id"
      },
      {
        "name": "name",
        "desc": "云盘音乐名称"
      },
      {
        "name": "album_audio_id",
        "desc": "：专辑音频 id"
      }
    ]
  },
  {
    "route": "/user/video/collect",
    "title": "获取用户收藏的视频",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/user/video/love",
    "title": "获取用户喜欢的视频",
    "required": [],
    "optional": [
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/user/listen",
    "title": "获取用户听歌历史排行",
    "required": [],
    "optional": [
      {
        "name": "type",
        "desc": "：0 为获取最近一周前 120 首歌曲，1：获取全部累计前 120 首歌曲"
      }
    ]
  },
  {
    "route": "/user/history",
    "title": "获取用户最近听歌历史",
    "required": [],
    "optional": [
      {
        "name": "bp",
        "desc": "可以更加上一次返回值传入"
      }
    ]
  },
  {
    "route": "/lastest/songs/listen",
    "title": "获取继续播放信息（对应手机版首页显示继续播放入口）",
    "required": [],
    "optional": [
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/playlist/add",
    "title": "收藏歌单/新建歌单",
    "required": [
      {
        "name": "name",
        "desc": "歌单名称"
      },
      {
        "name": "list_create_userid",
        "desc": "歌单 list_create_userid"
      },
      {
        "name": "list_create_listid",
        "desc": "歌单 list_create_listid"
      }
    ],
    "optional": [
      {
        "name": "is_pri",
        "desc": "是否设为隐私，0：公开，1：隐私，仅支持创建歌单时传入"
      },
      {
        "name": "type",
        "desc": "1：为收藏歌单，0：创建歌单, 默认为 0"
      },
      {
        "name": "list_create_gid",
        "desc": "：歌单 list_create_gid"
      }
    ]
  },
  {
    "route": "/playlist/del",
    "title": "取消收藏歌单/删除歌单",
    "required": [
      {
        "name": "listid",
        "desc": "用户歌单 listid"
      }
    ],
    "optional": []
  },
  {
    "route": "/playlist/del?listid=xxx",
    "title": "取消收藏歌单/删除歌单",
    "required": [
      {
        "name": "listid",
        "desc": "用户歌单 listid"
      }
    ],
    "optional": []
  },
  {
    "route": "/playlist/tracks/add",
    "title": "对歌单添加歌曲",
    "required": [
      {
        "name": "listid",
        "desc": "用户歌单 listid"
      },
      {
        "name": "data",
        "desc": "歌曲数据, 格式为 歌曲名称|歌曲 hash|专辑 id|(mixsongid/album_audio_id)，最少需要 歌曲名称以及歌曲 hash(若返回错误则需要全部参数)， 支持多个，每"
      }
    ],
    "optional": []
  },
  {
    "route": "/playlist/tracks/del",
    "title": "对歌单删除歌曲",
    "required": [
      {
        "name": "listid",
        "desc": "用户歌单 listid"
      },
      {
        "name": "fileids",
        "desc": "歌单中歌曲的 fileid，可多个,用逗号隔开"
      }
    ],
    "optional": []
  },
  {
    "route": "/top/album",
    "title": "新碟上架",
    "required": [],
    "optional": [
      {
        "name": "type",
        "desc": "1：华语；2：欧美；3：日本；4：韩国；推荐为空，默认为空"
      },
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/album",
    "title": "专辑信息",
    "required": [
      {
        "name": "album_id",
        "desc": "专辑 id,可以传多个，以逗号分割"
      }
    ],
    "optional": [
      {
        "name": "fields",
        "desc": "需要返回的信息，可以传多个，以逗号分割，支持的值有 `trans_param` `special_tag` `authors` `album_name` `publish_date` `cover` `intro`"
      },
      {
        "name": "publish_company",
        "desc": "`type` `album_id` `language_id` `is_publish` `heat` `grade` `quality` `exclusive` `grade_count` `author_name` `sizable_cover`"
      },
      {
        "name": "language",
        "desc": "`category`"
      }
    ]
  },
  {
    "route": "/album/detail",
    "title": "专辑详情",
    "required": [
      {
        "name": "id",
        "desc": "专辑 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/album/songs",
    "title": "专辑音乐列表",
    "required": [
      {
        "name": "id",
        "desc": "专辑 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/song/url",
    "title": "获取音乐 URL",
    "required": [
      {
        "name": "hash",
        "desc": "音乐 hash"
      }
    ],
    "optional": [
      {
        "name": "album_id",
        "desc": "专辑 id"
      },
      {
        "name": "free_part",
        "desc": "是否返回试听部分（仅部分歌曲）"
      },
      {
        "name": "album_audio_id",
        "desc": "：专辑音频 id"
      },
      {
        "name": "quality",
        "desc": "：获取不同音质的 url"
      }
    ]
  },
  {
    "route": "/song/url/new",
    "title": "获取音乐 URL（新版）",
    "required": [
      {
        "name": "hash",
        "desc": "音乐 hash"
      }
    ],
    "optional": [
      {
        "name": "album_audio_id",
        "desc": "：专辑音频 id"
      },
      {
        "name": "free_part",
        "desc": "是否返回试听部分（仅部分歌曲）"
      },
      {
        "name": "album_audio_id",
        "desc": "：专辑音频 id"
      }
    ]
  },
  {
    "route": "/song/climax",
    "title": "获取歌曲高潮部分",
    "required": [
      {
        "name": "hash",
        "desc": "音乐 hash, 可以传多个，以逗号分割"
      }
    ],
    "optional": []
  },
  {
    "route": "/search",
    "title": "搜索",
    "required": [
      {
        "name": "keywords",
        "desc": "关键词"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "type",
        "desc": "搜索类型；默认为单曲，special：歌单，lyric：歌词，song：单曲，album：专辑，author：歌手，mv：mv"
      }
    ]
  },
  {
    "route": "/search/default",
    "title": "默认搜索关键词",
    "required": [],
    "optional": []
  },
  {
    "route": "/search/complex",
    "title": "综合搜索",
    "required": [
      {
        "name": "keywords",
        "desc": "关键词"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/search/hot",
    "title": "热搜列表",
    "required": [],
    "optional": []
  },
  {
    "route": "/search/suggest",
    "title": "搜索建议",
    "required": [],
    "optional": [
      {
        "name": "albumTipCount",
        "desc": "专辑返回数量"
      },
      {
        "name": "correctTipCount",
        "desc": "目前未知，可能是歌单"
      },
      {
        "name": "mvTipCount",
        "desc": "MV 返回数量"
      },
      {
        "name": "musicTipCount",
        "desc": "音乐返回数量"
      }
    ]
  },
  {
    "route": "/search/lyric",
    "title": "歌词搜索",
    "required": [
      {
        "name": "keywords",
        "desc": "关键词，与 hash 二选一"
      },
      {
        "name": "hash",
        "desc": "歌曲 hash，与 keyword 二选一"
      }
    ],
    "optional": [
      {
        "name": "album_audio_id",
        "desc": "专辑音乐 id,"
      },
      {
        "name": "man",
        "desc": "是否返回多个歌词，`yes`：返回多个， `no`：返回一个。 默认为`no`"
      }
    ]
  },
  {
    "route": "/lyric",
    "title": "获取歌词",
    "required": [
      {
        "name": "id",
        "desc": "歌词 id, 可以从 [`/search/lyric`](#歌词搜搜) 接口中获取"
      },
      {
        "name": "accesskey",
        "desc": "歌词 accesskey, 可以从 [`/search/lyric`](#歌词搜搜) 接口中获取"
      }
    ],
    "optional": [
      {
        "name": "fmt",
        "desc": "歌词类型，lrc 为普通歌词，krc 为逐字歌词"
      },
      {
        "name": "decode",
        "desc": "是否解码，传入该参数这返回解码后的歌词"
      }
    ]
  },
  {
    "route": "/playlist/tags",
    "title": "歌单分类",
    "required": [],
    "optional": []
  },
  {
    "route": "/top/playlist",
    "title": "歌单",
    "required": [
      {
        "name": "category_id",
        "desc": "tag，0：推荐，11292：HI-RES，其他可以从 [`/playlist/tags`](#歌单分类) 接口中获取（接口下的 `tag_id` 为 `category_id`的值）"
      }
    ],
    "optional": [
      {
        "name": "withsong",
        "desc": "是否返回歌曲列表（不全），0：不返回，1：返回"
      },
      {
        "name": "withtag",
        "desc": "是否返回歌单分类，0：不返回，1：返回"
      }
    ]
  },
  {
    "route": "/theme/playlist",
    "title": "主题歌单",
    "required": [],
    "optional": []
  },
  {
    "route": "/playlist/effect",
    "title": "音效歌单",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/playlist/detail",
    "title": "获取歌单详情",
    "required": [
      {
        "name": "ids",
        "desc": "歌单中的 `global_collection_id`，可以传多个，用逗号分隔"
      }
    ],
    "optional": []
  },
  {
    "route": "/playlist/track/all",
    "title": "获取歌单所有歌曲",
    "required": [
      {
        "name": "id",
        "desc": "歌单中的 `global_collection_id`"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/playlist/track/all/new",
    "title": "获取歌单所有歌曲(新版)",
    "required": [
      {
        "name": "lisdid",
        "desc": "歌单中的 `listid`"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/playlist/similar",
    "title": "相似歌单",
    "required": [
      {
        "name": "ids",
        "desc": "：歌单 global_collection_id，支持多个，每个以逗号分隔"
      }
    ],
    "optional": []
  },
  {
    "route": "/theme/playlist/track",
    "title": "获取主题歌单所有歌曲",
    "required": [
      {
        "name": "theme_id",
        "desc": "主题歌单 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/theme/music",
    "title": "获取主题音乐",
    "required": [],
    "optional": []
  },
  {
    "route": "/theme/music/detail",
    "title": "获取主题音乐详情",
    "required": [
      {
        "name": "id",
        "desc": "主题音乐 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/top/card",
    "title": "歌曲推荐",
    "required": [
      {
        "name": "card_id",
        "desc": "1：对应安卓 精选好歌随心听 || 私人专属好歌，2：对应安卓 经典怀旧金曲，3：对应安卓 热门好歌精选，4：对应安卓 小众宝藏佳作，5：未知，6：对应"
      }
    ],
    "optional": []
  },
  {
    "route": "/top/card",
    "title": "歌曲推荐（概念版）",
    "required": [
      {
        "name": "card_id",
        "desc": "3006: VIP 专属推荐，3001: 私人专属好歌，3004: 小众宝藏佳作，3014: 喜欢这首歌的 TA 也喜欢，3101: 概念 er 新推，3005: 潮流尝鲜"
      }
    ],
    "optional": [
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/images",
    "title": "获取歌手和专辑图片",
    "required": [
      {
        "name": "hash",
        "desc": "歌曲 hash, 可以传多个，每个以逗号分开"
      }
    ],
    "optional": [
      {
        "name": "album_id",
        "desc": "专辑 id, 可以传多个，每个以逗号分开"
      },
      {
        "name": "album_audio_id",
        "desc": "专辑音乐 id, 可以传多个，每个以逗号分开"
      },
      {
        "name": "count",
        "desc": "最多返回多少张图片，默认为 5"
      }
    ]
  },
  {
    "route": "/images/audio",
    "title": "获取歌手图片",
    "required": [
      {
        "name": "hash",
        "desc": "歌曲 hash, 可以传多个，每个以逗号分开"
      }
    ],
    "optional": [
      {
        "name": "audio_id",
        "desc": "音乐 id, 可以传多个，每个以逗号分开"
      },
      {
        "name": "album_audio_id",
        "desc": "专辑音乐 id, 可以传多个，每个以逗号分开"
      },
      {
        "name": "filename",
        "desc": "音乐文件名称, 可以传多个，每个以逗号分开"
      },
      {
        "name": "count",
        "desc": "最多返回多少张图片，默认为 5"
      }
    ]
  },
  {
    "route": "/audio",
    "title": "获取音乐相关信息",
    "required": [
      {
        "name": "hash",
        "desc": "歌曲 hash, 可以传多个，每个以逗号分开"
      }
    ],
    "optional": []
  },
  {
    "route": "/audio/related",
    "title": "获取更多音乐版本",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "：音乐的 mixsongid/album_audio_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "show_type",
        "desc": "：是否返回分类"
      },
      {
        "name": "sort",
        "desc": "：排序，支持 `all`，`hot`，`new`"
      },
      {
        "name": "type",
        "desc": "分类"
      },
      {
        "name": "show_detail",
        "desc": "：是否返回详情，否则只返回总数，0：只返回总数，不传或者其他都返回详情"
      }
    ]
  },
  {
    "route": "/audio/accompany/matching",
    "title": "获取音乐伴奏信息",
    "required": [
      {
        "name": "hash",
        "desc": "：音乐 hash"
      },
      {
        "name": "fileName",
        "desc": "音乐 fileName"
      },
      {
        "name": "mixid",
        "desc": "音乐的 mixsongid/album_audio_id"
      }
    ],
    "optional": []
  },
  {
    "route": "/audio/ktv/total",
    "title": "获取音乐 K 歌数量",
    "required": [
      {
        "name": "songId",
        "desc": "：音乐 songid, 该字段需要请求 [获取音乐伴奏信息](#获取音乐伴奏信息) 获取"
      },
      {
        "name": "singerName",
        "desc": "：歌手名称，多个以 `、` 隔开，也可以到 [获取音乐伴奏信息](#获取音乐伴奏信息) 中获取"
      },
      {
        "name": "songHash",
        "desc": "：音乐 hash, 该字段需要请求 [获取音乐伴奏信息](#获取音乐伴奏信息) 获取"
      }
    ],
    "optional": []
  },
  {
    "route": "/privilege/lite",
    "title": "获取音乐详情",
    "required": [
      {
        "name": "hash",
        "desc": "歌曲 hash, 可以传多个，每个以逗号分开"
      }
    ],
    "optional": []
  },
  {
    "route": "/krm/audio",
    "title": "获取音乐专辑/歌手信息",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "专辑音乐 id (album_audio_id/MixSongID 均可以), 可以传多个，每个以逗号分开"
      }
    ],
    "optional": [
      {
        "name": "fields",
        "desc": "可以传 `album_info` `authors.base` `base` `audio_info`, `authors.ip`, `extra`, `tags`, `tagmap` 每个 field 以逗号分开"
      }
    ]
  },
  {
    "route": "/personal/fm",
    "title": "私人 FM(对应手机和 pc 端的猜你喜欢)",
    "required": [],
    "optional": [
      {
        "name": "hash",
        "desc": "音乐 hash, 建议"
      },
      {
        "name": "songid",
        "desc": "音乐 songid, 建议"
      },
      {
        "name": "playtime",
        "desc": "已播放时间, 建议"
      },
      {
        "name": "mode",
        "desc": "获取模式，默认为 normal, normal：发现，small： 小众，peak：30s"
      },
      {
        "name": "action",
        "desc": "默认为 play, garbage: 为不喜欢"
      },
      {
        "name": "song_pool_id",
        "desc": "： 手机版的 AI，0：Alpha 根据口味推荐相似歌曲, 1：Beta 根据风格推荐相似歌曲, 2：Gamma"
      },
      {
        "name": "is_overplay",
        "desc": "是否已播放完成"
      },
      {
        "name": "remain_songcnt",
        "desc": "剩余未播放歌曲数, 默认为 0，大于 4 不返回推荐歌曲，建议"
      }
    ]
  },
  {
    "route": "/pc/diantai",
    "title": "banner",
    "required": [],
    "optional": []
  },
  {
    "route": "/yueku/banner",
    "title": "乐库 banner",
    "required": [],
    "optional": []
  },
  {
    "route": "/yueku/fm",
    "title": "乐库电台",
    "required": [],
    "optional": []
  },
  {
    "route": "/yueku",
    "title": "乐库",
    "required": [],
    "optional": []
  },
  {
    "route": "/fm/class",
    "title": "电台",
    "required": [],
    "optional": []
  },
  {
    "route": "/fm/recommend",
    "title": "电台 - 推荐",
    "required": [],
    "optional": []
  },
  {
    "route": "/fm/image",
    "title": "电台 - 图片",
    "required": [
      {
        "name": "fmid",
        "desc": "fmid，可以传多个，以逗号分割"
      }
    ],
    "optional": []
  },
  {
    "route": "/fm/songs",
    "title": "电台 - 音乐列表",
    "required": [
      {
        "name": "fmid",
        "desc": "fmid，可以传多个，以逗号分割"
      }
    ],
    "optional": [
      {
        "name": "fmtype",
        "desc": "fmtype, 可以传多个，以逗号分割"
      },
      {
        "name": "fmoffset",
        "desc": "歌曲偏移，可以传多个，以逗号分割"
      },
      {
        "name": "fmsize",
        "desc": "歌曲列表大小，可以传多个，以逗号分割"
      }
    ]
  },
  {
    "route": "/top/ip",
    "title": "编辑精选",
    "required": [],
    "optional": []
  },
  {
    "route": "/ip",
    "title": "编辑精选数据",
    "required": [
      {
        "name": "id",
        "desc": "ip id"
      }
    ],
    "optional": [
      {
        "name": "type",
        "desc": "数据类型，audios: 音乐, albums: 专辑, videos: 视频, author_list: 歌手"
      },
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/ip/playlist",
    "title": "编辑精选歌单",
    "required": [
      {
        "name": "id",
        "desc": "ip id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/ip/zone",
    "title": "编辑精选专区",
    "required": [],
    "optional": []
  },
  {
    "route": "/ip/zone/home",
    "title": "编辑精选专区详情",
    "required": [
      {
        "name": "id",
        "desc": "ip id"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/vip",
    "title": "领取 VIP（需要登陆，该接口为测试接口,仅限概念版使用，该接口目前不可使用）",
    "required": [],
    "optional": []
  },
  {
    "route": "/youth/day/vip",
    "title": "领取一天 VIP（需要登陆，该接口为测试接口,仅限概念版使用）",
    "required": [
      {
        "name": "receive_day",
        "desc": "领取 VIP 日期，格式为：2026-01-30"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/day/vip/upgrade",
    "title": "升级概念版 VIP（需要登录，需要先领取一天 VIP，该接口为测试接口,仅限概念版使用）",
    "required": [],
    "optional": []
  },
  {
    "route": "/youth/month/vip/record",
    "title": "获取当月已领取 VIP 天数（需要登陆，该接口为测试接口,仅限概念版使用）",
    "required": [],
    "optional": []
  },
  {
    "route": "/youth/union/vip",
    "title": "获取已领取 VIP 状态（需要登陆，该接口为测试接口,仅限概念版使用）",
    "required": [],
    "optional": []
  },
  {
    "route": "/artist/lists",
    "title": "获取歌手列表",
    "required": [],
    "optional": [
      {
        "name": "sextypes",
        "desc": "：性别类型，0：全部，1：男，2：女，3：组合"
      },
      {
        "name": "type",
        "desc": "：类型，0：全部，1：华语，2：欧美，3：日韩，4：其他，5：日本，6：韩国"
      },
      {
        "name": "musician",
        "desc": "：音乐人，3：为音乐人,0：默认"
      },
      {
        "name": "hotsize",
        "desc": "：返回热门数量，默认 30"
      }
    ]
  },
  {
    "route": "/artist/detail",
    "title": "获取歌手详情",
    "required": [
      {
        "name": "id",
        "desc": "： 歌手 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/artist/albums",
    "title": "获取歌手专辑",
    "required": [
      {
        "name": "id",
        "desc": "： 歌手 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "sort",
        "desc": "排序，hot : 热门, new: 最新"
      }
    ]
  },
  {
    "route": "/artist/audios",
    "title": "获取歌手单曲",
    "required": [
      {
        "name": "id",
        "desc": "： 歌手 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "sort",
        "desc": "排序，hot : 热门, new: 最新"
      }
    ]
  },
  {
    "route": "/artist/videos",
    "title": "获取歌手 MV",
    "required": [
      {
        "name": "id",
        "desc": "： 歌手 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "tag",
        "desc": "official: 官方版本，live：现场版本，fan：饭制版本，artist: 歌手发布, all: 获取全部，默认为获取全部"
      }
    ]
  },
  {
    "route": "/artist/follow",
    "title": "关注歌手",
    "required": [
      {
        "name": "id",
        "desc": "歌手 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/artist/unfollow",
    "title": "取消关注歌手",
    "required": [
      {
        "name": "id",
        "desc": "歌手 id"
      }
    ],
    "optional": []
  },
  {
    "route": "/artist/follow/newsongs",
    "title": "获取关注歌手新歌",
    "required": [],
    "optional": [
      {
        "name": "last_album_id",
        "desc": "最后专辑 id"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30,"
      },
      {
        "name": "opt_sort",
        "desc": "排序，1：时间，2：亲密度，默认为 1(时间)"
      }
    ]
  },
  {
    "route": "/video/url",
    "title": "获取视频 url",
    "required": [
      {
        "name": "hash",
        "desc": "视频 hash"
      }
    ],
    "optional": []
  },
  {
    "route": "/kmr/audio/mv",
    "title": "获取歌曲 MV",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "专辑音乐 id (album_audio_id/MixSongID 均可以), 可以传多个，每个以逗号分开,"
      }
    ],
    "optional": [
      {
        "name": "fields",
        "desc": "支持多个，每个以逗号分隔，支持的值有：mkv,tags,h264,h265,authors"
      }
    ]
  },
  {
    "route": "/video/privilege",
    "title": "获取视频相关信息",
    "required": [
      {
        "name": "hash",
        "desc": "视频 hash，可以传多个，以逗号隔开"
      }
    ],
    "optional": []
  },
  {
    "route": "/video/detail",
    "title": "获取视频详情",
    "required": [
      {
        "name": "id",
        "desc": "视频 id/video id"
      }
    ],
    "optional": []
  },
  {
    "route": "/top/song",
    "title": "新歌速递",
    "required": [],
    "optional": []
  },
  {
    "route": "/scene/lists",
    "title": "场景音乐列表",
    "required": [],
    "optional": []
  },
  {
    "route": "/scene/module",
    "title": "场景音乐详情",
    "required": [
      {
        "name": "id",
        "desc": "场景音乐 scene_id"
      }
    ],
    "optional": []
  },
  {
    "route": "/scene/list/v2",
    "title": "获取场景音乐讨论区",
    "required": [
      {
        "name": "id",
        "desc": "场景音乐 scene_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "sort",
        "desc": "排序，rec: 推荐，hot: 热门，new: 最新, 默认为推荐"
      }
    ]
  },
  {
    "route": "/scene/module/info",
    "title": "获取场景音乐模块 Tag",
    "required": [
      {
        "name": "id",
        "desc": "场景音乐 scene_id"
      },
      {
        "name": "module_id",
        "desc": "场景音乐 module_id"
      }
    ],
    "optional": []
  },
  {
    "route": "/scene/collection/list",
    "title": "获取场景音乐歌单列表",
    "required": [
      {
        "name": "tag_id",
        "desc": "场景音乐 tag_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/scene/video/list",
    "title": "获取场景音乐视频列表",
    "required": [
      {
        "name": "tag_id",
        "desc": "场景音乐视频 tag_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/scene/audio/list",
    "title": "获取场景音乐音乐列表",
    "required": [
      {
        "name": "id",
        "desc": "场景音乐 scene_id"
      },
      {
        "name": "module_id",
        "desc": "场景音乐 module_id"
      },
      {
        "name": "tag",
        "desc": "场景音乐 tag_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/everyday/recommend",
    "title": "每日推荐",
    "required": [],
    "optional": [
      {
        "name": "platform",
        "desc": "：设备类型，默认为 ios,支持 android 和 ios"
      }
    ]
  },
  {
    "route": "/everyday/history",
    "title": "历史推荐",
    "required": [
      {
        "name": "platform",
        "desc": "：设备类型，默认为 ios,支持 android 和 ios"
      }
    ],
    "optional": [
      {
        "name": "mode",
        "desc": "：当 mode 为 list 时，则返回历史推荐列表，当 mode 为 song 时则返回当前歌曲列表，支持参数为：list 和 song,"
      }
    ]
  },
  {
    "route": "/everyday/style/recommend",
    "title": "风格推荐",
    "required": [],
    "optional": [
      {
        "name": "platform",
        "desc": "：设备类型，默认为 ios,支持 android 和 ios"
      },
      {
        "name": "tagids",
        "desc": "：支持多个，每个以逗号分隔，该接口下可获取 tag 信息"
      }
    ]
  },
  {
    "route": "/rank/list",
    "title": "排行列表",
    "required": [],
    "optional": [
      {
        "name": "withsong",
        "desc": "：是否返回歌曲（部分）"
      }
    ]
  },
  {
    "route": "/rank/top",
    "title": "排行榜推荐列表",
    "required": [],
    "optional": []
  },
  {
    "route": "/rank/vol",
    "title": "排行榜往期列表",
    "required": [
      {
        "name": "rankid",
        "desc": "：排行榜 id"
      }
    ],
    "optional": [
      {
        "name": "rank_cid",
        "desc": "：排行榜 cid"
      }
    ]
  },
  {
    "route": "/rank/info",
    "title": "排行榜信息",
    "required": [
      {
        "name": "rankid",
        "desc": "：排行榜 id"
      }
    ],
    "optional": [
      {
        "name": "rank_cid",
        "desc": "：排行榜 cid"
      },
      {
        "name": "album_img",
        "desc": "：是否返回专辑图片，1：返回，0：不返回，默认返回"
      },
      {
        "name": "zone",
        "desc": "：排行榜 zone"
      }
    ]
  },
  {
    "route": "/rank/audio",
    "title": "排行榜歌曲列表",
    "required": [
      {
        "name": "rankid",
        "desc": "：排行榜 id"
      }
    ],
    "optional": [
      {
        "name": "rank_cid",
        "desc": "：若需要返回往期歌曲列表，则该参数为必填，否则默认返回最新一期，[`/rank/vol`](#排行榜往期列表) 返回值中，`volid` 则为该参数"
      },
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/favorite/count",
    "title": "歌曲收藏数",
    "required": [
      {
        "name": "mixsongids",
        "desc": "：音乐 mixsongid，多个以逗号分隔"
      }
    ],
    "optional": []
  },
  {
    "route": "/comment/count",
    "title": "歌曲评论数",
    "required": [
      {
        "name": "hash",
        "desc": "：音乐 hash"
      },
      {
        "name": "special_id",
        "desc": "：为 评论下的 special_child_id 字段"
      }
    ],
    "optional": []
  },
  {
    "route": "/comment/music",
    "title": "歌曲评论",
    "required": [
      {
        "name": "mixsongid",
        "desc": "：音乐 mixsongid"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "show_classify",
        "desc": "： 是否返回分类列表，0 为不返回，1 为返回"
      },
      {
        "name": "show_hotword_list",
        "desc": "：是否返回热词，0 为不返回，1 为返回"
      }
    ]
  },
  {
    "route": "/comment/music/classify",
    "title": "歌曲评论-根据分类返回",
    "required": [
      {
        "name": "mixsongid",
        "desc": "：音乐 mixsongid"
      },
      {
        "name": "type_id",
        "desc": "：分类 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "sort",
        "desc": "：排序，1 为正序，2 为倒序"
      }
    ]
  },
  {
    "route": "/comment/music/hotword",
    "title": "歌曲评论-根据热词返回",
    "required": [
      {
        "name": "mixsongid",
        "desc": "：音乐 mixsongid"
      },
      {
        "name": "hot_word",
        "desc": "：热词"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/comment/floor",
    "title": "楼层评论",
    "required": [
      {
        "name": "special_id",
        "desc": "：为 评论下的 special_child_id 字段"
      },
      {
        "name": "mixsongid",
        "desc": "：为 歌曲的 mixsongid"
      },
      {
        "name": "tid",
        "desc": "：评论 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/comment/playlist",
    "title": "歌单评论",
    "required": [
      {
        "name": "id",
        "desc": "：歌单 global_collection_id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "show_classify",
        "desc": "： 是否返回分类列表，0 为不返回，1 为返回"
      },
      {
        "name": "show_hotword_list",
        "desc": "：是否返回热词，0 为不返回，1 为返回"
      }
    ]
  },
  {
    "route": "/comment/album",
    "title": "专辑评论",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      },
      {
        "name": "show_classify",
        "desc": "： 是否返回分类列表，0 为不返回，1 为返回"
      },
      {
        "name": "show_hotword_list",
        "desc": "：是否返回热词，0 为不返回，1 为返回"
      }
    ]
  },
  {
    "route": "/sheet/list",
    "title": "歌曲曲谱",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "：音乐的 mixsongid/album_audio_id"
      }
    ],
    "optional": [
      {
        "name": "opern_type",
        "desc": "：曲谱类型，0：全部，1：钢琴，2：吉他，3：鼓，98：简谱，99：其他"
      },
      {
        "name": "page",
        "desc": "： 页码"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/sheet/detail",
    "title": "曲谱详情",
    "required": [
      {
        "name": "id",
        "desc": "：曲谱 id,"
      },
      {
        "name": "source",
        "desc": "：曲谱 source,"
      }
    ],
    "optional": []
  },
  {
    "route": "/sheet/hot",
    "title": "推荐曲谱",
    "required": [],
    "optional": [
      {
        "name": "opern_type",
        "desc": "：曲谱类型，1：钢琴，2：吉他，3：鼓，98：简谱，99：其他"
      }
    ]
  },
  {
    "route": "/sheet/collection",
    "title": "曲谱合集",
    "required": [],
    "optional": [
      {
        "name": "position",
        "desc": "：2：精选谱单，3：音乐教材，4：古典钢琴"
      }
    ]
  },
  {
    "route": "/sheet/collection",
    "title": "曲谱合集详情",
    "required": [],
    "optional": [
      {
        "name": "collection_id",
        "desc": "：合集 id"
      },
      {
        "name": "page",
        "desc": "： 页码"
      }
    ]
  },
  {
    "route": "/playhistory/upload",
    "title": "提交听歌历史",
    "required": [
      {
        "name": "mxid",
        "desc": "： 专辑音乐 id (album_audio_id/MixSongID 均可以)"
      }
    ],
    "optional": [
      {
        "name": "ot",
        "desc": "：当前时间戳, 秒级，不要传入毫秒级，否者会返回错误，或者从 [`获取服务器时间`](#获取服务器时间) 中获取"
      },
      {
        "name": "pc",
        "desc": "当前播放次数，更新播放次数，当服务器的值大于传入值时，将维持服务最大值，否则更新"
      }
    ]
  },
  {
    "route": "/server/now",
    "title": "获取服务器时间",
    "required": [],
    "optional": []
  },
  {
    "route": "/brush",
    "title": "刷刷",
    "required": [],
    "optional": []
  },
  {
    "route": "/ai/recommend",
    "title": "AI 推荐",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "： 专辑音乐 id (album_audio_id/MixSongID 均可以), 可以传多个，每个以逗号分开,"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/channel/all",
    "title": "频道 - 获取用户所有频道",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/youth/channel/detail",
    "title": "频道 - 详情",
    "required": [
      {
        "name": "global_collection_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以), 可以传多个，每个以逗号分开,"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/channel/amway",
    "title": "频道 - 频道安利",
    "required": [
      {
        "name": "global_collection_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以)"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/channel/similar",
    "title": "频道 - 相似频道",
    "required": [
      {
        "name": "channel_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以)"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/channel/sub",
    "title": "频道 - 订阅",
    "required": [
      {
        "name": "global_collection_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以)"
      }
    ],
    "optional": [
      {
        "name": "t",
        "desc": "：1 为订阅，0 为取消订阅，不传默认为订阅"
      }
    ]
  },
  {
    "route": "/youth/channel/song",
    "title": "频道 - 音乐故事",
    "required": [
      {
        "name": "global_collection_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以)"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/youth/channel/song/detail",
    "title": "频道 - 音乐故事详情",
    "required": [
      {
        "name": "global_collection_id",
        "desc": "：频道 id (global_collection_id / channel_id 均可以)"
      },
      {
        "name": "fileid",
        "desc": "音乐故事 fileid"
      }
    ],
    "optional": []
  },
  {
    "route": "/youth/dynamic/recent",
    "title": "动态 - 最常访问",
    "required": [],
    "optional": []
  },
  {
    "route": "/youth/user/song",
    "title": "获取用户公开的音乐",
    "required": [
      {
        "name": "userid",
        "desc": "：用户 id"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/longaudio/daily/recommend",
    "title": "听书 - 每日推荐",
    "required": [],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  },
  {
    "route": "/longaudio/rank/recommend",
    "title": "听书 - 排行榜推荐",
    "required": [],
    "optional": []
  },
  {
    "route": "/longaudio/vip/recommend",
    "title": "听书 - VIP 推荐",
    "required": [],
    "optional": []
  },
  {
    "route": "/longaudio/week/recommend",
    "title": "听书 - 每周推荐",
    "required": [],
    "optional": []
  },
  {
    "route": "/longaudio/album/detail",
    "title": "听书 - 专辑详情",
    "required": [
      {
        "name": "album_id",
        "desc": "专辑 id 可以传多个，每个以逗号分开,"
      }
    ],
    "optional": []
  },
  {
    "route": "/longaudio/album/audios",
    "title": "听书 - 专辑音乐列表",
    "required": [
      {
        "name": "album_id",
        "desc": "专辑 id 可以传多个"
      }
    ],
    "optional": []
  },
  {
    "route": "/song/ranking",
    "title": "歌曲详情 - 歌曲成绩单",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "： 专辑音乐 id (album_audio_id/MixSongID 均可以),"
      }
    ],
    "optional": []
  },
  {
    "route": "/song/ranking/filter",
    "title": "歌曲详情 - 歌曲成绩单详情",
    "required": [
      {
        "name": "album_audio_id",
        "desc": "： 专辑音乐 id (album_audio_id/MixSongID 均可以),"
      }
    ],
    "optional": [
      {
        "name": "page",
        "desc": "：页数"
      },
      {
        "name": "pagesize",
        "desc": "每页页数, 默认为 30"
      }
    ]
  }
]
"""";
}
