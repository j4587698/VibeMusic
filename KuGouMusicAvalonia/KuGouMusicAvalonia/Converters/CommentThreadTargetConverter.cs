using System;
using System.Collections.Generic;
using Avalonia.Data.Converters;

namespace KuGouMusicAvalonia.Converters;

public sealed class CommentThreadTargetConverter : IMultiValueConverter
{
    public static readonly CommentThreadTargetConverter Instance = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        var matches = values.Count >= 4 &&
            values[2] is string targetId &&
            values[3] is true &&
            ((values[0] as string) == targetId || (values[1] as string) == targetId);

        return (parameter as string) switch
        {
            "invert" => !matches,
            "label" => matches ? "收起" : "查看回复",
            _ => matches
        };
    }
}
