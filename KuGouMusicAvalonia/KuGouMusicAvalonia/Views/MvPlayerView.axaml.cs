using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KuGouMusicAvalonia.Services;
using LuminaUI.Controls;
using LuminaUI.Video;

namespace KuGouMusicAvalonia.Views;

public partial class MvPlayerView : UserControl
{
    private Window? _fullScreenWindow;
    private WindowState _windowStateBeforeFullScreen;
    private IDisposable? _backRegistration;
    private string? _loadedVideoUrl;
    private bool _isAttached;
    private bool _isFullScreen;

    public MvPlayerView()
    {
        InitializeComponent();
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        MvPlayerControl.Error += OnPlayerError;
        MvPlayerControl.FullScreenRequested += OnFullScreenRequested;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttached = true;
        _fullScreenWindow = TopLevel.GetTopLevel(this) as Window;
        if (_fullScreenWindow is not null)
        {
            _fullScreenWindow.PropertyChanged += OnWindowPropertyChanged;
            _fullScreenWindow.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        }

        _backRegistration = LuminaBackDispatcher.FindFor(this)?.Register(this, HandleBack);
        AttachPlaybackService();
        Dispatcher.UIThread.Post(() =>
        {
            if (_isAttached && IsEffectivelyVisible &&
                LuminaShell.FindFor(this)?.ActiveRouteContent is LuminaPage { NavigationKey: "NavMvPlayer" })
            {
                MvPlayerControl.Focus();
            }
        }, DispatcherPriority.Loaded);
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        ExitFullScreen(restoreWindow: true);
        _backRegistration?.Dispose();
        _backRegistration = null;
        if (_fullScreenWindow is not null)
        {
            _fullScreenWindow.PropertyChanged -= OnWindowPropertyChanged;
            _fullScreenWindow.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
            _fullScreenWindow = null;
        }

        MvPlaybackService.Instance.PropertyChanged -= OnPlaybackPropertyChanged;
        MvPlaybackService.Instance.Stop();
        MvPlayerControl.Player = null;
        _loadedVideoUrl = null;
    }

    private void AttachPlaybackService()
    {
        MvPlaybackService.Instance.PropertyChanged -= OnPlaybackPropertyChanged;
        MvPlaybackService.Instance.PropertyChanged += OnPlaybackPropertyChanged;
        LoadVideoIfReady();
    }

    private void OnPlaybackPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MvPlaybackService.VideoUrl) && e.PropertyName is not (null or ""))
        {
            return;
        }

        Dispatcher.UIThread.Post(LoadVideoIfReady);
    }

    private void LoadVideoIfReady()
    {
        var playback = MvPlaybackService.Instance;
        if (!_isAttached)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(playback.VideoUrl))
        {
            _loadedVideoUrl = null;
            MvPlayerControl.Player = null;
            return;
        }

        if (string.Equals(_loadedVideoUrl, playback.VideoUrl, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            MvPlayerControl.Player ??= MvVideoPlayerService.CreatePlayer();
            if (MvPlayerControl.Player is null)
            {
                throw new InvalidOperationException("无法创建视频播放器");
            }

            MvPlayerControl.Player.Source = new Uri(playback.VideoUrl, UriKind.Absolute);
            MvPlayerControl.Player.Play();
            _loadedVideoUrl = playback.VideoUrl;
            playback.Status = "正在播放";
        }
        catch (Exception ex)
        {
            MvPlayerControl.Player = null;
            _loadedVideoUrl = null;
            playback.Status = $"播放器启动失败：{ex.Message}";
        }
    }

    private void OnPlayerError(object? sender, VideoErrorEventArgs e)
    {
        MvPlaybackService.Instance.Status = $"视频播放错误：{e.Message}";
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !IsEffectivelyVisible || !MvPlayerControl.EnableKeyboardShortcuts ||
            e.KeyModifiers != KeyModifiers.None ||
            LuminaShell.FindFor(this)?.ActiveRouteContent is not LuminaPage { NavigationKey: "NavMvPlayer" })
        {
            return;
        }

        if (e.Key == Key.F11 || (e.Key == Key.Escape && _isFullScreen))
        {
            OnFullScreenRequested(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    private void OnFullScreenRequested(object? sender, EventArgs e)
    {
        if (_isFullScreen)
        {
            ExitFullScreen(restoreWindow: true);
            return;
        }

        if (_fullScreenWindow is not null)
        {
            _windowStateBeforeFullScreen = _fullScreenWindow.WindowState;
        }

        _isFullScreen = true;
        ApplyFullScreenLayout();
        MvPlayerControl.IsFullScreen = true;
        if (_fullScreenWindow is not null)
        {
            _fullScreenWindow.WindowState = WindowState.FullScreen;
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_isFullScreen &&
            e.Property == Window.WindowStateProperty &&
            _fullScreenWindow?.WindowState != WindowState.FullScreen)
        {
            ExitFullScreen(restoreWindow: false);
        }
    }

    private bool HandleBack()
    {
        if (!_isFullScreen)
        {
            return false;
        }

        ExitFullScreen(restoreWindow: true);
        return true;
    }

    private void ExitFullScreen(bool restoreWindow)
    {
        if (!_isFullScreen)
        {
            return;
        }

        _isFullScreen = false;
        ApplyFullScreenLayout();
        MvPlayerControl.IsFullScreen = false;
        if (restoreWindow &&
            _fullScreenWindow is { } window &&
            window.WindowState == WindowState.FullScreen)
        {
            window.WindowState = _windowStateBeforeFullScreen;
        }
    }

    private void ApplyFullScreenLayout()
    {
        MvPlayerHeader.IsVisible = !_isFullScreen;
        MvPlayerLayout.Margin = _isFullScreen ? new Thickness(0) : new Thickness(24, 16);
        MvPlayerLayout.RowSpacing = _isFullScreen ? 0 : 20;
        MvPlayerFrame.CornerRadius = _isFullScreen ? new CornerRadius(0) : new CornerRadius(20);
        MvPlayerFrame.BorderThickness = _isFullScreen ? new Thickness(0) : new Thickness(1);
    }
}
