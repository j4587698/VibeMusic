using Avalonia.Controls;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.Controls;

public partial class SongMvButton : UserControl
{
    private int _lookupGeneration;
    private KugouVideo? _video;

    public SongMvButton()
    {
        InitializeComponent();
        IsVisible = false;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        var generation = ++_lookupGeneration;
        _video = null;
        IsVisible = false;
        if (DataContext is KugouSong song)
        {
            _ = ResolveMvAsync(song, generation);
        }
    }

    private async Task ResolveMvAsync(KugouSong song, int generation)
    {
        try
        {
            var video = await SongMvLookupService.Instance.GetMvAsync(song);
            if (generation != _lookupGeneration || !ReferenceEquals(DataContext, song))
            {
                return;
            }

            _video = video;
            IsVisible = video is not null && !string.IsNullOrWhiteSpace(video.Hash);
        }
        catch
        {
            // The lookup service reports the failed batch once, rather than flooding the UI per row.
        }
    }

    private async void OnMvButtonClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is KugouSong song && _video is { } video)
        {
            await MvPlaybackService.Instance.PlayAsync(video, song.Artist);
        }
    }
}
