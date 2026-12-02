using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System.Windows.Input;

namespace KuGouMusicAvalonia.Controls;

public partial class MusicSongItem : UserControl
{
    public MusicSongItem()
    {
        ConfirmRemoveFromPlaylistCommand = new RelayCommand(ConfirmRemoveFromPlaylist);
        InitializeComponent();
    }

    public ICommand ConfirmRemoveFromPlaylistCommand { get; }

    public bool FocusPlayButton() => PlaySongButton.Focus(NavigationMethod.Directional);

    private void ConfirmRemoveFromPlaylist()
    {
        if (DataContext is KugouSong song && RemoveFromPlaylistCommand?.CanExecute(song) == true)
        {
            RemoveFromPlaylistCommand.Execute(song);
        }
    }

    private void OnAddToPlaylistClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is KugouSong song)
        {
            ShellNavigationService.Instance.AddSongToPlaylist(song);
        }
    }

    public static readonly StyledProperty<ICommand?> PlayCommandProperty =
        AvaloniaProperty.Register<MusicSongItem, ICommand?>(nameof(PlayCommand));

    public ICommand? PlayCommand
    {
        get => GetValue(PlayCommandProperty);
        set => SetValue(PlayCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> AddToQueueCommandProperty =
        AvaloniaProperty.Register<MusicSongItem, ICommand?>(nameof(AddToQueueCommand));

    public ICommand? AddToQueueCommand
    {
        get => GetValue(AddToQueueCommandProperty);
        set => SetValue(AddToQueueCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> CloudDeleteCommandProperty =
        AvaloniaProperty.Register<MusicSongItem, ICommand?>(nameof(CloudDeleteCommand));

    public ICommand? CloudDeleteCommand
    {
        get => GetValue(CloudDeleteCommandProperty);
        set => SetValue(CloudDeleteCommandProperty, value);
    }

    public static readonly StyledProperty<bool> ShowCloudDeleteButtonProperty =
        AvaloniaProperty.Register<MusicSongItem, bool>(nameof(ShowCloudDeleteButton));

    public bool ShowCloudDeleteButton
    {
        get => GetValue(ShowCloudDeleteButtonProperty);
        set => SetValue(ShowCloudDeleteButtonProperty, value);
    }

    public static readonly StyledProperty<ICommand?> RemoveFromPlaylistCommandProperty =
        AvaloniaProperty.Register<MusicSongItem, ICommand?>(nameof(RemoveFromPlaylistCommand));

    public ICommand? RemoveFromPlaylistCommand
    {
        get => GetValue(RemoveFromPlaylistCommandProperty);
        set => SetValue(RemoveFromPlaylistCommandProperty, value);
    }

    public static readonly StyledProperty<bool> ShowRemoveFromPlaylistButtonProperty =
        AvaloniaProperty.Register<MusicSongItem, bool>(nameof(ShowRemoveFromPlaylistButton));

    public bool ShowRemoveFromPlaylistButton
    {
        get => GetValue(ShowRemoveFromPlaylistButtonProperty);
        set => SetValue(ShowRemoveFromPlaylistButtonProperty, value);
    }

    public static readonly StyledProperty<ICommand?> DownloadCommandProperty =
        AvaloniaProperty.Register<MusicSongItem, ICommand?>(nameof(DownloadCommand));

    public ICommand? DownloadCommand
    {
        get => GetValue(DownloadCommandProperty);
        set => SetValue(DownloadCommandProperty, value);
    }

    public static readonly StyledProperty<string> PlayButtonToolTipProperty =
        AvaloniaProperty.Register<MusicSongItem, string>(nameof(PlayButtonToolTip), "播放/暂停");

    public string PlayButtonToolTip
    {
        get => GetValue(PlayButtonToolTipProperty);
        set => SetValue(PlayButtonToolTipProperty, value);
    }

    public static readonly StyledProperty<bool> ShowDownloadButtonProperty =
        AvaloniaProperty.Register<MusicSongItem, bool>(nameof(ShowDownloadButton), true);

    public bool ShowDownloadButton
    {
        get => GetValue(ShowDownloadButtonProperty);
        set => SetValue(ShowDownloadButtonProperty, value);
    }

    public static readonly StyledProperty<IBrush?> ItemBackgroundProperty =
        AvaloniaProperty.Register<MusicSongItem, IBrush?>(nameof(ItemBackground));

    public IBrush? ItemBackground
    {
        get => GetValue(ItemBackgroundProperty);
        set => SetValue(ItemBackgroundProperty, value);
    }

    public static readonly StyledProperty<IBrush?> ItemBorderBrushProperty =
        AvaloniaProperty.Register<MusicSongItem, IBrush?>(nameof(ItemBorderBrush));

    public IBrush? ItemBorderBrush
    {
        get => GetValue(ItemBorderBrushProperty);
        set => SetValue(ItemBorderBrushProperty, value);
    }

    public static readonly StyledProperty<double> CoverWidthProperty =
        AvaloniaProperty.Register<MusicSongItem, double>(nameof(CoverWidth), 46.0);

    public double CoverWidth
    {
        get => GetValue(CoverWidthProperty);
        set => SetValue(CoverWidthProperty, value);
    }

    public static readonly StyledProperty<double> CoverHeightProperty =
        AvaloniaProperty.Register<MusicSongItem, double>(nameof(CoverHeight), 46.0);

    public double CoverHeight
    {
        get => GetValue(CoverHeightProperty);
        set => SetValue(CoverHeightProperty, value);
    }
}
