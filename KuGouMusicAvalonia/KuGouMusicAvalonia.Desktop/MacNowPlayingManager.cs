using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using KuGouMusicAvalonia.Services;

namespace KuGouMusicAvalonia.Desktop;

internal sealed class MacNowPlayingManager : IDisposable
{
    private const string NativeLibrary = "libVibeMusicMac.dylib";
    private static readonly HttpClient CoverClient = new();
    private static MacNowPlayingManager? _current;
    private readonly PlayerService _player = PlayerService.Instance;
    private readonly PlaybackCommand _commandHandler;
    private CancellationTokenSource? _coverCancellation;
    private byte[]? _artwork;
    private string? _coverUrl;
    private bool _disposed;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PlaybackCommand(int command, double position);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void VibeNowPlayingStart(PlaybackCommand callback);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void VibeNowPlayingUpdate(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? title,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? artist,
        double duration, double position, [MarshalAs(UnmanagedType.I1)] bool playing,
        byte[]? artwork, int artworkLength);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void VibeNowPlayingStop();

    private MacNowPlayingManager()
    {
        _commandHandler = HandleCommand;
        VibeNowPlayingStart(_commandHandler);
        _player.PropertyChanged += OnPlayerPropertyChanged;
        UpdateArtwork();
        UpdateNowPlaying();
    }

    public static void Initialize()
    {
        if (OperatingSystem.IsMacOS())
        {
            _current = new MacNowPlayingManager();
        }
    }

    public static void DisposeCurrent()
    {
        _current?.Dispose();
        _current = null;
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(PlayerService.CurrentSong)
            or nameof(PlayerService.CurrentTitle)
            or nameof(PlayerService.CurrentArtist)
            or nameof(PlayerService.CurrentCoverUrl)
            or nameof(PlayerService.IsPlaying)
            or nameof(PlayerService.Duration)
            or nameof(PlayerService.Progress)))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed)
            {
                return;
            }

            UpdateArtwork();

            UpdateNowPlaying();
        });
    }

    private void UpdateNowPlaying()
    {
        VibeNowPlayingUpdate(
            _player.HasSong ? _player.CurrentTitle : null,
            _player.HasSong ? _player.CurrentArtist : null,
            Math.Max(0, _player.Duration), Math.Max(0, _player.Progress),
            _player.IsPlaying, _artwork, _artwork?.Length ?? 0);
    }

    private void UpdateArtwork()
    {
        var url = _player.CurrentCoverUrl;
        if (string.Equals(url, _coverUrl, StringComparison.Ordinal))
        {
            return;
        }

        _coverCancellation?.Cancel();
        _coverCancellation?.Dispose();
        _coverCancellation = null;
        _coverUrl = url;
        _artwork = null;
        if (!string.IsNullOrWhiteSpace(url))
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                Trace.TraceWarning("Invalid macOS Now Playing artwork URL.");
                return;
            }

            _coverCancellation = new CancellationTokenSource();
            _ = LoadArtworkAsync(url, _coverCancellation.Token);
        }
    }

    private async Task LoadArtworkAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await CoverClient.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (!_disposed && !cancellationToken.IsCancellationRequested && _coverUrl == url)
                {
                    _artwork = bytes;
                    UpdateNowPlaying();
                }
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException ex)
        {
            Trace.TraceWarning("Timed out loading macOS Now Playing artwork: {0}", ex.Message);
        }
        catch (HttpRequestException ex)
        {
            Trace.TraceWarning("Failed to load macOS Now Playing artwork: {0}", ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            Trace.TraceWarning("Invalid macOS Now Playing artwork URL: {0}", ex.Message);
        }
    }

    private void HandleCommand(int command, double position)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            if (_disposed || !_player.HasSong)
            {
                return;
            }

            try
            {
                switch (command)
                {
                    case 1 when !_player.IsPlaying:
                    case 2 when _player.IsPlaying:
                    case 3:
                        _player.TogglePlayPause();
                        break;
                    case 4:
                        await _player.SkipNextAsync();
                        break;
                    case 5:
                        await _player.SkipPreviousAsync();
                        break;
                    case 6 when double.IsFinite(position):
                        _player.Progress = Math.Clamp(position, 0, Math.Max(0, _player.Duration));
                        UpdateNowPlaying();
                        break;
                }
            }
            catch (Exception ex)
            {
                Trace.TraceError("macOS Now Playing command failed: {0}", ex);
                _player.StatusMessage = "系统媒体控制操作失败";
                _player.LastErrorDetail = ex.ToString();
            }
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _player.PropertyChanged -= OnPlayerPropertyChanged;
        _coverCancellation?.Cancel();
        _coverCancellation?.Dispose();
        VibeNowPlayingStop();
    }
}
