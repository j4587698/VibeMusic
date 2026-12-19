using KuGou.Lite;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.Services;

public sealed class SongMvLookupService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan BatchDelay = TimeSpan.FromMilliseconds(80);

    public static SongMvLookupService Instance { get; } = new();

    private readonly object _gate = new();
    private readonly Queue<long> _queuedIds = new();
    private readonly Dictionary<long, KugouVideo?> _cache = new();
    private readonly Dictionary<long, TaskCompletionSource<KugouVideo?>> _pending = new();
    private bool _isProcessing;

    private SongMvLookupService()
    {
    }

    public Task<KugouVideo?> GetMvAsync(KugouSong song)
    {
        ArgumentNullException.ThrowIfNull(song);
        if (!string.IsNullOrWhiteSpace(song.MvHash))
        {
            return Task.FromResult<KugouVideo?>(new KugouVideo
            {
                Hash = song.MvHash,
                Title = song.Title,
                ArtistName = song.Artist
            });
        }

        var albumAudioId = song.MixSongId;
        if (albumAudioId <= 0)
        {
            return Task.FromResult<KugouVideo?>(null);
        }

        lock (_gate)
        {
            if (_cache.TryGetValue(albumAudioId, out var cached))
            {
                return Task.FromResult(cached);
            }

            if (_pending.TryGetValue(albumAudioId, out var pending))
            {
                return pending.Task;
            }

            var completion = new TaskCompletionSource<KugouVideo?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(albumAudioId, completion);
            _queuedIds.Enqueue(albumAudioId);

            if (!_isProcessing)
            {
                _isProcessing = true;
                _ = ProcessQueueAsync();
            }

            return completion.Task;
        }
    }

    private async Task ProcessQueueAsync()
    {
        await Task.Delay(BatchDelay).ConfigureAwait(false);

        while (true)
        {
            long[] batch;
            lock (_gate)
            {
                if (_queuedIds.Count == 0)
                {
                    _isProcessing = false;
                    return;
                }

                batch = Enumerable.Range(0, Math.Min(BatchSize, _queuedIds.Count))
                    .Select(_ => _queuedIds.Dequeue())
                    .ToArray();
            }

            await ResolveBatchAsync(batch).ConfigureAwait(false);
        }
    }

    private async Task ResolveBatchAsync(long[] albumAudioIds)
    {
        try
        {
            var result = await MusicService.Client.GetSongMvsTypedAsync(albumAudioIds).ConfigureAwait(false);
            if (MusicService.TryGetResponseError(result.Raw, out var errorMessage, out _, out _))
            {
                throw new InvalidOperationException(errorMessage);
            }

            var videosBySongId = result.Items
                .Where(video => !string.IsNullOrWhiteSpace(video.Hash) && !string.IsNullOrWhiteSpace(video.AlbumAudioId))
                .GroupBy(video => video.AlbumAudioId!, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

            foreach (var albumAudioId in albumAudioIds)
            {
                videosBySongId.TryGetValue(albumAudioId.ToString(CultureInfo.InvariantCulture), out var video);
                Complete(albumAudioId, video);
            }
        }
        catch (Exception ex)
        {
            ShellNavigationService.Instance.ShowToast($"歌曲 MV 信息加载失败：{ex.Message}");
            foreach (var albumAudioId in albumAudioIds)
            {
                Fail(albumAudioId, ex);
            }
        }
    }

    private void Complete(long albumAudioId, KugouVideo? video)
    {
        TaskCompletionSource<KugouVideo?>? completion;
        lock (_gate)
        {
            _cache[albumAudioId] = video;
            _pending.Remove(albumAudioId, out completion);
        }

        completion?.TrySetResult(video);
    }

    private void Fail(long albumAudioId, Exception exception)
    {
        TaskCompletionSource<KugouVideo?>? completion;
        lock (_gate)
        {
            _pending.Remove(albumAudioId, out completion);
        }

        completion?.TrySetException(exception);
    }
}
