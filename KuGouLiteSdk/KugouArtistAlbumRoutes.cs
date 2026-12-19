using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace KuGou.Lite;

public sealed partial class KugouLiteClient
{
    private Task<KugouResponse> InvokeArtistAlbumsRouteAsync(
        Dictionary<string, object?> values,
        CancellationToken cancellationToken)
    {
        if (!values.TryGetValue("id", out var artistId) || artistId is null)
        {
            throw new ArgumentException("The artist albums route requires an artist id.", nameof(values));
        }

        var page = values.TryGetValue("page", out var pageValue) && int.TryParse(pageValue?.ToString(), out var parsedPage)
            ? Math.Max(1, parsedPage)
            : 1;
        var pageSize = values.TryGetValue("pagesize", out var pageSizeValue) && int.TryParse(pageSizeValue?.ToString(), out var parsedPageSize)
            ? Math.Clamp(parsedPageSize, 1, 100)
            : 30;
        var sort = values.TryGetValue("sort", out var sortValue) ? sortValue?.ToString() : null;

        return RawGatewayAsync(
            "https://openapi.kugou.com/kmr/v1/author/albums",
            HttpMethod.Post,
            body: D(
                ("author_id", artistId),
                ("pagesize", pageSize),
                ("page", page),
                ("sort", string.Equals(sort, "hot", StringComparison.OrdinalIgnoreCase) ? 3 : 1),
                ("category", 1),
                ("area_code", "all")),
            headers: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["x-router"] = "openapi.kugou.com",
                ["kg-tid"] = "36"
            },
            cancellationToken: cancellationToken);
    }
}
