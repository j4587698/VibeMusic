using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KuGou.Lite;
using KuGouMusicAvalonia.Controls;
using KuGouMusicAvalonia.Services;
using KuGouMusicAvalonia.ViewModels;
using LuminaUI.Controls;
using LuminaUI.Services;

namespace KuGouMusicAvalonia.Views;

public partial class MainView : UserControl
{
    private static readonly TimeSpan AndroidBackExitWindow = TimeSpan.FromSeconds(2);

    private static readonly HashSet<string> RootNavigationKeys = new(StringComparer.Ordinal)
    {
        "NavDiscover",
        "NavPlaylists",
        "NavArtists",
        "NavRankings",
        "NavSearch",
        "NavSettings"
    };

    private static readonly HashSet<string> InnerNavigationKeys = new(StringComparer.Ordinal)
    {
        "NavHistory",
        "NavCloud",
        "NavPlaylistDetail",
        "NavArtistDetail",
        "NavRankingDetail",
        "NavMvPlayer",
        "NavAlbumDetail"
    };

    private readonly List<PageContentHost> _pageHosts = new();

    private MainViewModel? _viewModel;
    private bool _routesRegistered;
    private bool _syncingActiveNavigationKey;
    private bool _isStackOperationRunning;
    private DateTimeOffset _lastUnhandledAndroidBackRequestedAt;
    private readonly DispatcherTimer _tvSeekTimer = new();
    private LuminaPlaybackSlider? _tvSeekSlider;
    private Key? _tvSeekKey;
    private int _tvNavigationVersion;

    public MainView()
    {
        InitializeComponent();
        if (PlatformApplicationService.IsTelevision)
        {
            Classes.Add("tv");
            XYFocus.SetNavigationModes(this, XYFocusNavigationModes.Enabled);
            AddHandler(KeyDownEvent, OnTvPlaybackKeyDown, RoutingStrategies.Tunnel);
            AddHandler(KeyUpEvent, OnTvPlaybackKeyUp, RoutingStrategies.Tunnel);
            AddHandler(LostFocusEvent, OnTvPlaybackLostFocus, RoutingStrategies.Bubble);
            AddHandler(GotFocusEvent, OnTvGotFocus, RoutingStrategies.Bubble);
            AddHandler(KeyDownEvent, OnTvNavigationKeyDown, RoutingStrategies.Tunnel);
            _tvSeekTimer.Tick += OnTvSeekTick;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            UpdateLayoutMode();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        UpdateLayoutMode();

        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        }

        _routesRegistered = false;
        _pageHosts.Clear();
        AppShell.ClearRoutes();
        _viewModel = DataContext as MainViewModel;
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            RegisterShellRoutes();
            NavigateRoot(_viewModel.ActiveNavigationKey, closeMenuOnNavigate: false);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        AppShell.PropertyChanged += AppShell_PropertyChanged;
        AppShell.UnhandledBackRequested += OnUnhandledBackRequested;

        var navigation = ShellNavigationService.Instance;
        navigation.NavigationRequested += OnNavigationRequested;
        navigation.BackRequested += OnBackRequested;
        navigation.NowPlayingRequested += OnNowPlayingRequested;
        navigation.NowPlayingCloseRequested += OnBackRequested;
        navigation.LyricsRequested += OnLyricsRequested;
        navigation.MvPlayerRequested += OnMvPlayerRequested;
        navigation.PlaylistDetailRequested += OnPlaylistDetailRequested;
        navigation.RankingDetailRequested += OnRankingDetailRequested;
        navigation.ArtistDetailRequested += OnArtistDetailRequested;
        navigation.AlbumDetailRequested += OnAlbumDetailRequested;
        navigation.AddSongToPlaylistRequested += OnAddSongToPlaylistRequested;
        navigation.ToastRequested += OnToastRequested;
        AuthSessionService.Instance.SessionExpired += OnSessionExpired;

        RegisterShellRoutes();
        if (_viewModel != null)
        {
            NavigateRoot(_viewModel.ActiveNavigationKey, closeMenuOnNavigate: false);
        }

        if (PlatformApplicationService.IsTelevision)
        {
            LayoutUpdated += OnTvLayoutUpdated;
            Dispatcher.UIThread.Post(FocusTvStartingControl, DispatcherPriority.Loaded);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ++_tvNavigationVersion;
        StopTvSeeking();
        LayoutUpdated -= OnTvLayoutUpdated;
        AppShell.PropertyChanged -= AppShell_PropertyChanged;
        AppShell.UnhandledBackRequested -= OnUnhandledBackRequested;

        var navigation = ShellNavigationService.Instance;
        navigation.NavigationRequested -= OnNavigationRequested;
        navigation.BackRequested -= OnBackRequested;
        navigation.NowPlayingRequested -= OnNowPlayingRequested;
        navigation.NowPlayingCloseRequested -= OnBackRequested;
        navigation.LyricsRequested -= OnLyricsRequested;
        navigation.MvPlayerRequested -= OnMvPlayerRequested;
        navigation.PlaylistDetailRequested -= OnPlaylistDetailRequested;
        navigation.RankingDetailRequested -= OnRankingDetailRequested;
        navigation.ArtistDetailRequested -= OnArtistDetailRequested;
        navigation.AlbumDetailRequested -= OnAlbumDetailRequested;
        navigation.AddSongToPlaylistRequested -= OnAddSongToPlaylistRequested;
        navigation.ToastRequested -= OnToastRequested;
        AuthSessionService.Instance.SessionExpired -= OnSessionExpired;

        base.OnDetachedFromVisualTree(e);
    }

    private void OnTvPlaybackKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is not Visual source ||
            source.FindAncestorOfType<LuminaPlaybackSlider>(true) is not { } slider ||
            !slider.IsKeyboardFocusWithin)
        {
            return;
        }

        if (e.Key is Key.Up or Key.Down)
        {
            StopTvSeeking();
            var next = TopLevel.GetTopLevel(this)?.FocusManager?.FindNextElement(
                e.Key == Key.Up ? NavigationDirection.Up : NavigationDirection.Down);
            next?.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            if (_tvSeekKey == e.Key && _tvSeekSlider == slider)
            {
                return;
            }

            StopTvSeeking();
            _tvSeekKey = e.Key;
            _tvSeekSlider = slider;
            AdjustTvPlayback(slider, e.Key, 5);
            _tvSeekTimer.Interval = TimeSpan.FromMilliseconds(600);
            _tvSeekTimer.Start();
        }
    }

    private void OnTvPlaybackKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == _tvSeekKey)
        {
            StopTvSeeking();
            e.Handled = true;
        }
    }

    private void OnTvPlaybackLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_tvSeekSlider != null && !_tvSeekSlider.IsKeyboardFocusWithin)
        {
            StopTvSeeking();
        }
    }

    private void OnTvSeekTick(object? sender, EventArgs e)
    {
        if (_tvSeekSlider is not { IsKeyboardFocusWithin: true } slider || _tvSeekKey is not { } key)
        {
            StopTvSeeking();
            return;
        }

        AdjustTvPlayback(slider, key, 10);
        _tvSeekTimer.Interval = TimeSpan.FromMilliseconds(200);
    }

    private static void AdjustTvPlayback(LuminaPlaybackSlider slider, Key key, double seconds)
    {
        var target = Math.Clamp(slider.Value + (key == Key.Right ? seconds : -seconds), slider.Minimum, slider.Maximum);
        slider.SetCurrentValue(LuminaPlaybackSlider.ValueProperty, target);
    }

    private void StopTvSeeking()
    {
        _tvSeekTimer.Stop();
        _tvSeekSlider = null;
        _tvSeekKey = null;
    }

    private void OnTvGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.Source is Control control && e.NavigationMethod == NavigationMethod.Directional)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (control.IsFocused && TopLevel.GetTopLevel(control) != null)
                {
                    control.BringIntoView(new Rect(control.Bounds.Size).Inflate(12));
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private void OnTvNavigationKeyDown(object? sender, KeyEventArgs e)
    {
        var navigationVersion = ++_tvNavigationVersion;
        if (e.Source is not Control control || control is not (Button or LuminaCard))
        {
            return;
        }

        if (control is LuminaCard && e.Key is Key.Enter or Key.Space)
        {
            var command = LuminaCommand.GetTappedCommand(control);
            var parameter = LuminaCommand.GetTappedCommandParameter(control);
            if (command?.CanExecute(parameter) == true)
            {
                command.Execute(parameter);
                e.Handled = true;
            }
            return;
        }

        var direction = e.Key switch
        {
            Key.Up => NavigationDirection.Up,
            Key.Down => NavigationDirection.Down,
            Key.Left => NavigationDirection.Left,
            Key.Right => NavigationDirection.Right,
            _ => (NavigationDirection?)null
        };
        if (direction == null)
        {
            return;
        }

        var horizontal = e.Key is Key.Left or Key.Right;
        var songItem = control.FindAncestorOfType<MusicSongItem>();
        if (songItem != null && horizontal)
        {
            return;
        }
        if (TryMoveTvListItem(songItem ?? control, e.Key, navigationVersion))
        {
            e.Handled = true;
            return;
        }

        foreach (var ancestor in control.GetVisualAncestors())
        {
            if (ancestor is not ScrollViewer scroll ||
                (horizontal ? scroll.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled ||
                              scroll.Extent.Width <= scroll.Viewport.Width + 1
                            : scroll.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled ||
                              scroll.Extent.Height <= scroll.Viewport.Height + 1))
            {
                continue;
            }

            var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
            var options = new FindNextElementOptions
            {
                SearchRoot = scroll,
                FocusedElement = control,
                IgnoreOcclusivity = true
            };
            if (focusManager?.FindNextElement(direction.Value, options) is { } next &&
                next is Visual visual && visual.GetVisualAncestors().Contains(scroll) &&
                next != control && next.Focus(NavigationMethod.Directional))
            {
                e.Handled = true;
                return;
            }

            var offset = scroll.Offset;
            var step = horizontal ? scroll.Viewport.Width * 0.6 : scroll.Viewport.Height * 0.6;
            var forward = e.Key is Key.Down or Key.Right;
            var current = horizontal ? offset.X : offset.Y;
            var maximum = horizontal
                ? scroll.Extent.Width - scroll.Viewport.Width
                : scroll.Extent.Height - scroll.Viewport.Height;
            var target = Math.Clamp(current + (forward ? step : -step), 0, maximum);
            if (Math.Abs(target - current) < 1)
            {
                continue;
            }

            scroll.Offset = horizontal ? new Vector(target, offset.Y) : new Vector(offset.X, target);
            Dispatcher.UIThread.Post(() =>
            {
                if (navigationVersion == _tvNavigationVersion && control.IsFocused && TopLevel.GetTopLevel(scroll) != null)
                {
                    if (focusManager?.FindNextElement(direction.Value, options) is Visual targetVisual &&
                        targetVisual is IInputElement targetElement && targetVisual.GetVisualAncestors().Contains(scroll))
                    {
                        targetElement.Focus(NavigationMethod.Directional);
                    }
                }
            }, DispatcherPriority.Loaded);
            e.Handled = true;
            return;
        }

        if (TopLevel.GetTopLevel(this)?.FocusManager?.FindNextElement(direction.Value) is { } outside &&
            outside != control && outside.Focus(NavigationMethod.Directional))
        {
            e.Handled = true;
        }
    }

    private bool TryMoveTvListItem(Control control, Key key, int navigationVersion)
    {
        if (control.FindAncestorOfType<ItemsControl>() is not { } items)
        {
            return false;
        }

        var song = control is MusicSongItem && key is (Key.Up or Key.Down);
        var card = control is LuminaCard && key is (Key.Left or Key.Right) &&
                   items.ItemsPanelRoot is VirtualizingStackPanel { Orientation: Avalonia.Layout.Orientation.Horizontal };
        if (!song && !card)
        {
            return false;
        }

        var index = items.Items.IndexOf(control.DataContext);
        if (index < 0)
        {
            return false;
        }

        var nextIndex = index + (key is Key.Down or Key.Right ? 1 : -1);
        if (nextIndex < 0 || nextIndex >= items.ItemCount)
        {
            return card && key == Key.Right;
        }
        if (song && items.Items[nextIndex] is not KugouSong)
        {
            return false;
        }

        var nextItem = items.Items[nextIndex];
        // Realize the next item before moving focus; the next container may not exist yet.
        items.ScrollIntoView(nextIndex);
        Dispatcher.UIThread.Post(() =>
        {
            if (navigationVersion != _tvNavigationVersion || TopLevel.GetTopLevel(items) == null ||
                nextIndex >= items.ItemCount || !Equals(items.Items[nextIndex], nextItem))
            {
                return;
            }

            var container = items.ContainerFromIndex(nextIndex);
            if (song)
            {
                var nextSong = container?.GetVisualDescendants().OfType<MusicSongItem>().FirstOrDefault();
                if (nextSong?.FocusPlayButton() == true)
                {
                    nextSong.BringIntoView(new Rect(nextSong.Bounds.Size).Inflate(12));
                }
            }
            else
            {
                container?.GetVisualDescendants().OfType<LuminaCard>().FirstOrDefault()?.Focus(NavigationMethod.Directional);
            }
        }, DispatcherPriority.Loaded);
        return true;
    }

    private void OnAddSongToPlaylistRequested(KugouSong song)
    {
        if (_viewModel != null) _ = _viewModel.OpenPlaylistPickerAsync(song);
    }

    private void OnToastRequested(string message, TimeSpan? duration)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            AppShell.ShowToast(message, duration ?? TimeSpan.FromSeconds(2.5));
        });
    }

    private bool _isSessionExpiredDialogOpen;

    private async void OnSessionExpired(object? sender, AuthSessionExpiredEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        _viewModel.HandleSessionExpired(e.Message);

        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            // 移动端：没有窗口级对话框，用 Toast 提示，并直接跳到“我的”页面。
            AppShell.ShowToast("登录已失效，请在“我的”页面重新登录", TimeSpan.FromSeconds(4));
            ShellNavigationService.Instance.Navigate("NavSettings");
            return;
        }

        if (_isSessionExpiredDialogOpen)
        {
            return;
        }

        _isSessionExpiredDialogOpen = true;
        try
        {
            var relogin = await LuminaDialogService.Instance.ShowConfirmAsync(
                window,
                "登录已失效",
                $"{e.Message}\n\n在线歌单、云盘、我喜欢和 VIP 权益需要重新登录后才能使用。",
                confirmText: "重新登录",
                cancelText: "稍后");

            if (relogin)
            {
                _viewModel.OpenLoginCommand.Execute(null);
            }
        }
        finally
        {
            _isSessionExpiredDialogOpen = false;
        }
    }

    private void OnUnhandledBackRequested(object? sender, LuminaBackRequestedEventArgs e)
    {
        if (!OperatingSystem.IsAndroid())
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now - _lastUnhandledAndroidBackRequestedAt <= AndroidBackExitWindow)
        {
            _lastUnhandledAndroidBackRequestedAt = default;
            e.Handled = PlatformApplicationService.TryExitApplication();
            return;
        }

        _lastUnhandledAndroidBackRequestedAt = now;
        e.Handled = true;
        AppShell.ShowToast("再按一次关闭界面", AndroidBackExitWindow);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (PlatformApplicationService.IsTelevision &&
            e.PropertyName == nameof(MainViewModel.IsFirstLaunchDisclaimerDialogOpen) &&
            _viewModel?.IsFirstLaunchDisclaimerDialogOpen == false)
        {
            Dispatcher.UIThread.Post(FocusTvStartingControl, DispatcherPriority.Loaded);
        }

        if (e.PropertyName == nameof(MainViewModel.IsQueueOpen))
        {
            if (_viewModel?.IsQueueOpen == true && _viewModel.Player.CurrentSong != null)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    QueueListBox.ScrollIntoView(_viewModel.Player.CurrentSong);
                }, Avalonia.Threading.DispatcherPriority.Loaded);
            }
        }

        if (e.PropertyName == nameof(MainViewModel.PageBottomInset))
        {
            UpdatePageBottomInset();
        }

        if (e.PropertyName == nameof(MainViewModel.ActiveNavigationKey) &&
            !_syncingActiveNavigationKey &&
            _viewModel != null &&
            RootNavigationKeys.Contains(_viewModel.ActiveNavigationKey))
        {
            NavigateRoot(_viewModel.ActiveNavigationKey);
        }
    }

    private void FocusTvStartingControl()
    {
        if (TopLevel.GetTopLevel(this) == null || _viewModel == null)
        {
            return;
        }

        var focused = _viewModel.IsFirstLaunchDisclaimerDialogOpen
            ? TvDisclaimerDecline.Focus(NavigationMethod.Directional)
            : TvSearchNavigation.Focus(NavigationMethod.Directional);
        if (focused)
        {
            LayoutUpdated -= OnTvLayoutUpdated;
        }
    }

    private void OnTvLayoutUpdated(object? sender, EventArgs e) => FocusTvStartingControl();

    private void UpdatePageBottomInset()
    {
        if (_viewModel == null)
        {
            return;
        }

        double inset = _viewModel.PageBottomInset;
        foreach (var host in _pageHosts)
        {
            host.BottomInset = inset;
        }
    }

    private void RegisterShellRoutes()
    {
        if (_viewModel == null || _routesRegistered)
        {
            return;
        }

        AppShell.ClearRoutes();
        foreach (var key in RootNavigationKeys)
        {
            AppShell.RegisterRoute(key, () => CreateShellPage(key, _viewModel.ResolveRootNavigationPage(key)));
        }

        _routesRegistered = true;
    }

    private PageContentHost CreatePageHost(object viewModel)
    {
        var host = new PageContentHost
        {
            Content = viewModel
        };

        // 这里刻意不使用 ReflectionBinding：它带有 RequiresUnreferencedCode/RequiresDynamicCode，
        // 在 NativeAOT 发布时会产生 IL2026/IL3050 且行为不可靠。改为直接订阅 INotifyPropertyChanged。
        _pageHosts.Add(host);
        if (_viewModel != null)
        {
            host.BottomInset = _viewModel.PageBottomInset;
        }

        return host;
    }

    private LuminaPage CreateShellPage(string navigationKey, object viewModel, string? shellTitle = null)
    {
        return new LuminaPage
        {
            NavigationKey = navigationKey,
            ShellTitle = shellTitle ?? ResolveShellTitle(navigationKey, viewModel),
            Content = CreatePageHost(viewModel),
            Padding = default
        };
    }

    private void NavigateRoot(string navigationKey, bool closeMenuOnNavigate = true)
    {
        if (_viewModel == null || !RootNavigationKeys.Contains(navigationKey))
        {
            return;
        }

        if (TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavMvPlayer")
        {
            MvPlaybackService.Instance.Stop();
        }

        RegisterShellRoutes();
        AppShell.NavigateTo(navigationKey, closeMenuOnNavigate);
    }

    private async void OnNavigationRequested(string navigationKey)
    {
        if (RootNavigationKeys.Contains(navigationKey))
        {
            SyncActiveNavigationKey(navigationKey);
            NavigateRoot(navigationKey);
            return;
        }

        if (InnerNavigationKeys.Contains(navigationKey))
        {
            await PushInnerPageAsync(navigationKey);
            return;
        }

        if (navigationKey == "NavNowPlaying")
        {
            OnNowPlayingRequested();
        }
        else if (navigationKey == "NavLyrics")
        {
            OnLyricsRequested();
        }
    }

    private async void OnBackRequested()
    {
        await PopShellAsync();
    }

    private async void OnNowPlayingRequested()
    {
        if (_viewModel == null || TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavNowPlaying")
        {
            return;
        }

        await PushPageAsync(_viewModel.NowPlayingPage, "NavNowPlaying", fullScreen: true);
    }

    private async void OnLyricsRequested()
    {
        if (_viewModel == null || TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavLyrics")
        {
            return;
        }

        await PushPageAsync(_viewModel.LyricsPage, "NavLyrics", fullScreen: true);
    }

    private async void OnMvPlayerRequested()
    {
        if (_viewModel == null || TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavMvPlayer")
        {
            return;
        }

        await PushPageAsync(_viewModel.MvPlayerPage, "NavMvPlayer", shellTitle: "MV 播放", fullScreen: true);
    }

    private async Task PushInnerPageAsync(string navigationKey)
    {
        if (_viewModel == null || TryGetNavigationKey(AppShell.ActiveRouteContent) == navigationKey)
        {
            return;
        }

        var pageViewModel = _viewModel.ResolveInnerNavigationPage(navigationKey);
        if (pageViewModel == null)
        {
            return;
        }

        await PushPageAsync(pageViewModel, navigationKey);
    }

    private void OnPlaylistDetailRequested(KugouPlaylist playlist)
    {
        if (playlist == null)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            _isStackOperationRunning = false;
            var vm = new PlaylistDetailViewModel(playlist);
            await PushPageAsync(vm, "NavPlaylistDetail", shellTitle: vm.Title);
        });
    }

    private void OnRankingDetailRequested(KugouRank rank)
    {
        if (rank == null)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            _isStackOperationRunning = false;
            var vm = new RankingDetailViewModel(rank);
            await PushPageAsync(vm, "NavRankingDetail", shellTitle: vm.Title);
        });
    }

    private void OnArtistDetailRequested(KugouArtist artist)
    {
        if (artist == null)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            _isStackOperationRunning = false;
            var vm = new ArtistDetailViewModel(artist);
            await PushPageAsync(vm, "NavArtistDetail", shellTitle: vm.Title);
        });
    }

    private void OnAlbumDetailRequested(KugouAlbum album)
    {
        if (album == null || album.Id <= 0)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            _isStackOperationRunning = false;
            var vm = new AlbumDetailViewModel(album);
            await PushPageAsync(vm, "NavAlbumDetail", shellTitle: vm.Title);
        });
    }

    private async Task PushPageAsync(object viewModel, string navigationKey, string? shellTitle = null, bool fullScreen = false)
    {
        if (_isStackOperationRunning)
        {
            return;
        }

        if (TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavMvPlayer" &&
            navigationKey != "NavMvPlayer")
        {
            MvPlaybackService.Instance.Stop();
        }

        _isStackOperationRunning = true;
        try
        {
            var page = CreateShellPage(navigationKey, viewModel, shellTitle);
            await AppShell.PushAsync(page, CreatePushOptions(fullScreen));
            SyncActiveNavigationKey(navigationKey);
        }
        finally
        {
            _isStackOperationRunning = false;
        }
    }

    private async Task PopShellAsync()
    {
        if (_isStackOperationRunning)
        {
            return;
        }

        if (TryGetNavigationKey(AppShell.ActiveRouteContent) == "NavMvPlayer")
        {
            MvPlaybackService.Instance.Stop();
        }

        _isStackOperationRunning = true;
        try
        {
            await AppShell.PopAsync();
            var navigationKey = TryGetNavigationKey(AppShell.ActiveRouteContent);
            if (!string.IsNullOrWhiteSpace(navigationKey))
            {
                SyncActiveNavigationKey(navigationKey);
            }
        }
        finally
        {
            _isStackOperationRunning = false;
        }
    }

    private static LuminaShellPushOptions CreatePushOptions(bool fullScreen)
    {
        var options = new LuminaShellPushOptions(new CrossFade
        {
            Duration = TimeSpan.FromMilliseconds(250)
        });

        if (fullScreen)
        {
            options.ShowShellChrome = false;
            options.ShowShellHeader = false;
            options.ShowShellMenu = false;
        }

        return options;
    }

    private void AppShell_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != LuminaShell.ActiveRouteContentProperty)
        {
            return;
        }

        var navigationKey = TryGetNavigationKey(AppShell.ActiveRouteContent);
        if (!string.IsNullOrWhiteSpace(navigationKey))
        {
            SyncActiveNavigationKey(navigationKey);
        }
    }

    private void SyncActiveNavigationKey(string navigationKey)
    {
        if (_viewModel == null)
        {
            return;
        }

        _viewModel.IsInnerPageActive = InnerNavigationKeys.Contains(navigationKey);

        if (_viewModel.ActiveNavigationKey == navigationKey)
        {
            return;
        }

        _syncingActiveNavigationKey = true;
        try
        {
            _viewModel.ActiveNavigationKey = navigationKey;
        }
        finally
        {
            _syncingActiveNavigationKey = false;
        }
    }

    private static string? TryGetNavigationKey(Control? content)
    {
        return content switch
        {
            LuminaPage page => page.NavigationKey,
            _ => null
        };
    }

    private static string? ResolveShellTitle(string navigationKey, object? viewModel = null)
    {
        if (viewModel is PlaylistDetailViewModel playlistVm)
        {
            return string.IsNullOrWhiteSpace(playlistVm.Title) ? "歌单详情" : playlistVm.Title;
        }

        if (viewModel is ArtistDetailViewModel artistVm)
        {
            return string.IsNullOrWhiteSpace(artistVm.Title) ? "歌手详情" : artistVm.Title;
        }

        if (viewModel is AlbumDetailViewModel albumVm)
        {
            return string.IsNullOrWhiteSpace(albumVm.Title) ? "专辑详情" : albumVm.Title;
        }

        if (viewModel is RankingDetailViewModel rankVm)
        {
            return string.IsNullOrWhiteSpace(rankVm.Title) ? "排行榜" : rankVm.Title;
        }

        return navigationKey switch
        {
            "NavHistory" => "播放记录",
            "NavCloud" => "我的云盘",
            "NavPlaylistDetail" => "歌单详情",
            "NavArtistDetail" => "歌手详情",
            "NavRankingDetail" => "排行榜",
            "NavAlbumDetail" => "专辑详情",
            _ => null
        };
    }

    private void UpdateLayoutMode()
    {
        if (DataContext is MainViewModel viewModel)
        {
            var width = Bounds.Width;
            var height = Bounds.Height;
            var isLandscape = height > 0 && width > height;

            viewModel.IsCompactLayout = width > 0 && width < 680 && !isLandscape;
            viewModel.RenderScaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
            if (width > 0)
            {
                viewModel.QueuePopupWidth = Math.Clamp(width - 32, 300, 420);
            }
        }
    }
}
