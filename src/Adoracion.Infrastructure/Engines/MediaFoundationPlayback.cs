/*
 * This file is part of the Adoracion project (https://github.com/0r05c0/Adoracion).
 * Copyright (C) 2026 Matias Orosco
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * See the LICENSE file distributed with this project for full terms.
 */

using System.Runtime.InteropServices;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Vortice.MediaFoundation;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Plays media through Media Foundation on Windows and delivers BGRA frames.
/// </summary>
public sealed class MediaFoundationPlayback : IPlaybackService, IDurationProbe
{
    private static readonly string[] ExcludedExtensions = [".webm", ".flv", ".mkv"];
    private static int _startupCount;

    private readonly object _gate = new();
    private Thread? _thread;
    private IMFSourceReader? _reader;
    private volatile bool _stop;
    private volatile bool _paused;
    private long _seekRequest = -1;
    private long _timeMs;
    private long _durationMs;
    private int _width;
    private int _height;
    private int _stride;
    private bool _disposed;
    private volatile int _volume = 100;

    /// <summary>
    /// Gets the extensions Media Foundation plays. WebM, FLV, and MKV are excluded.
    /// </summary>
    public static IReadOnlyList<string> SupportedExtensions { get; } =
        MediaClassifier.AudioExtensions
            .Concat(MediaClassifier.VideoExtensions)
            .Where(extension => !ExcludedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            .ToArray();

    /// <summary>
    /// Gets the last playback error, or null when playback has not failed.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Gets whether the read loop is running.
    /// </summary>
    public bool IsPlaying { get; private set; }

    /// <summary>
    /// Gets whether the current item reached the end of the stream.
    /// </summary>
    public bool ReachedEnd { get; private set; }

    /// <summary>
    /// Occurs when a video frame has been decoded.
    /// </summary>
    public event EventHandler<VideoFrame>? FrameReady;

    /// <summary>
    /// Occurs when play, pause, stop, or the end of the stream changes playback.
    /// </summary>
    public event EventHandler? PlaybackStateChanged;

    /// <summary>
    /// Opens <paramref name="filePath"/> and starts reading frames.
    /// </summary>
    /// <param name="filePath">The media file.</param>
    /// <param name="token">Cancels the wait for the reader to open.</param>
    /// <returns>A task that completes when the reader is open.</returns>
    public Task PlayAsync(string filePath, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Media Foundation plays media on Windows.");

        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        Stop();

        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _stop = false;
        _paused = false;
        _seekRequest = -1;
        ReachedEnd = false;
        Error = null;
        _timeMs = 0;
        _thread = new Thread(() => ReadLoop(filePath, opened))
        {
            IsBackground = true,
            Name = "Media Foundation"
        };
        _thread.Start();
        return opened.Task.WaitAsync(token);
    }

    /// <summary>
    /// Pauses when playback is running, and resumes when it is paused.
    /// </summary>
    public void TogglePlayPause()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_reader is null && !IsPlaying)
            return;

        _paused = !_paused;
        IsPlaying = !_paused;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Stops reading and releases the current item.
    /// </summary>
    public void Stop()
    {
        _stop = true;
        _paused = false;
        var thread = _thread;
        _thread = null;
        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
            thread.Join(TimeSpan.FromSeconds(5));

        lock (_gate)
        {
            _reader?.Dispose();
            _reader = null;
        }

        if (IsPlaying || _timeMs != 0)
        {
            IsPlaying = false;
            _timeMs = 0;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Stores the volume. The audio renderer applies 0 to 100 as a fraction of full scale.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    public void SetVolume(int volume) => _volume = Math.Clamp(volume, 0, 100);

    /// <summary>
    /// Gets the volume last passed to <see cref="SetVolume"/>.
    /// </summary>
    public int Volume => _volume;

    /// <summary>
    /// Gets the current position in milliseconds.
    /// </summary>
    /// <returns>The playhead.</returns>
    public long GetTime() => Interlocked.Read(ref _timeMs);

    /// <summary>
    /// Seeks to <paramref name="time"/> milliseconds. The read loop applies it between samples.
    /// </summary>
    /// <param name="time">The position in milliseconds.</param>
    public void SetTime(long time)
    {
        if (time < 0)
            time = 0;

        Interlocked.Exchange(ref _timeMs, time);
        Interlocked.Exchange(ref _seekRequest, time);
    }

    /// <summary>
    /// Gets the item length in milliseconds.
    /// </summary>
    /// <returns>The duration.</returns>
    public long GetDuration() => Interlocked.Read(ref _durationMs);

    /// <summary>
    /// Reads the duration without playing the file.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The duration in milliseconds, or null.</returns>
    public Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return Task.FromResult<long?>(null);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureStarted();
            using var attributes = MediaFactory.MFCreateAttributes(1);
            using var reader = MediaFactory.MFCreateSourceReaderFromURL(path, attributes);
            return Task.FromResult<long?>(ReadDuration(reader));
        }
        catch (Exception)
        {
            return Task.FromResult<long?>(null);
        }
    }

    /// <summary>
    /// Stops playback and releases the reader.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Stop();
    }

    private void ReadLoop(string filePath, TaskCompletionSource opened)
    {
        Speaker? speaker = null;
        try
        {
            EnsureStarted();
            using var attributes = MediaFactory.MFCreateAttributes(1);
            attributes.Set(SourceReaderAttributeKeys.EnableVideoProcessing, 1u);
            var reader = MediaFactory.MFCreateSourceReaderFromURL(filePath, attributes);
            lock (_gate)
                _reader = reader;

            var hasVideo = TrySelectVideo(reader);
            speaker = Speaker.TryOpen(reader);
            if (!hasVideo && speaker is null)
                throw new InvalidOperationException("The file has no audio or video Media Foundation can play.");

            if (hasVideo)
                ReadFormat(reader);
            Interlocked.Exchange(ref _durationMs, ReadDuration(reader));

            IsPlaying = true;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            opened.TrySetResult();

            var clock = System.Diagnostics.Stopwatch.StartNew();
            var origin = 0L;
            var videoEnded = !hasVideo;
            while (!_stop && !videoEnded)
            {
                HoldWhilePaused(clock, speaker);
                if (_stop)
                    break;

                var seek = Interlocked.Exchange(ref _seekRequest, -1);
                if (seek >= 0)
                {
                    reader.SetCurrentPosition(seek * 10_000);
                    speaker?.Flush();
                    origin = seek;
                    clock.Restart();
                }

                var playedMs = origin + clock.ElapsedMilliseconds;
                speaker?.Pump(reader, playedMs, _volume);

                using var sample = reader.ReadSample(
                    SourceReaderIndex.FirstVideoStream,
                    SourceReaderControlFlag.None,
                    out _,
                    out var flags,
                    out var timestamp);
                if (flags.HasFlag(SourceReaderFlag.CurrentMediaTypeChanged))
                    ReadFormat(reader);
                if (flags.HasFlag(SourceReaderFlag.EndOfStream) || flags.HasFlag(SourceReaderFlag.Error))
                {
                    videoEnded = true;
                    break;
                }

                if (sample is null)
                    continue;

                Publish(sample);
                var mediaMs = Math.Max(0, timestamp / 10_000);
                Interlocked.Exchange(ref _timeMs, mediaMs);
                WaitUntil(clock, mediaMs - origin, () => speaker?.Pump(reader, origin + clock.ElapsedMilliseconds, _volume));
            }

            // Keep the audio renderer fed after the picture ends, and for files that have no picture.
            while (!_stop && speaker is not null && !speaker.Ended)
            {
                HoldWhilePaused(clock, speaker);
                if (_stop)
                    break;

                var seek = Interlocked.Exchange(ref _seekRequest, -1);
                if (seek >= 0)
                {
                    reader.SetCurrentPosition(seek * 10_000);
                    speaker.Flush();
                    origin = seek;
                    clock.Restart();
                }

                var playedMs = origin + clock.ElapsedMilliseconds;
                if (!hasVideo)
                    Interlocked.Exchange(ref _timeMs, playedMs);
                speaker.Pump(reader, playedMs, _volume);
                if (!speaker.Ended)
                    Thread.Sleep(15);
            }

            if (!_stop && (videoEnded || !hasVideo))
                Finish();
        }
        catch (Exception exception)
        {
            Error = exception.Message;
            IsPlaying = false;
            opened.TrySetException(exception);
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            speaker?.Dispose();
        }
    }

    private static bool TrySelectVideo(IMFSourceReader reader)
    {
        try
        {
            using var output = MediaFactory.MFCreateMediaType();
            output.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            output.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.Rgb32);
            reader.SetCurrentMediaType(SourceReaderIndex.FirstVideoStream, output);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void Finish()
    {
        IsPlaying = false;
        ReachedEnd = true;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void WaitUntil(System.Diagnostics.Stopwatch clock, long dueMs, Action? whileWaiting = null)
    {
        while (!_stop && !_paused && Interlocked.Read(ref _seekRequest) < 0 && clock.ElapsedMilliseconds < dueMs)
        {
            whileWaiting?.Invoke();
            Thread.Sleep(15);
        }
    }

    /// <summary>
    /// Freezes the playhead and the audio renderer until playback resumes.
    /// </summary>
    private void HoldWhilePaused(System.Diagnostics.Stopwatch clock, Speaker? speaker)
    {
        if (!_paused)
            return;

        clock.Stop();
        speaker?.Pause();
        while (_paused && !_stop)
            Thread.Sleep(15);

        if (_stop)
            return;

        clock.Start();
        speaker?.Resume();
    }

    /// <summary>
    /// Plays the first audio stream through the streaming audio renderer.
    /// </summary>
    private sealed class Speaker : IDisposable
    {
        private readonly IMFMediaSink _sink;
        private readonly IMFStreamSink _stream;
        private readonly IMFPresentationClock _clock;
        private readonly IMFSimpleAudioVolume? _volumeControl;
        private IMFSample? _pending;
        private long _pendingStamp;
        private int _applied = -1;
        private bool _disposed;

        private Speaker(IMFMediaSink sink, IMFStreamSink stream, IMFPresentationClock clock, IMFSimpleAudioVolume? volumeControl)
        {
            _sink = sink;
            _stream = stream;
            _clock = clock;
            _volumeControl = volumeControl;
        }

        public bool Ended { get; private set; }

        public static Speaker? TryOpen(IMFSourceReader reader)
        {
            IMFMediaType? mediaType = null;
            IMFMediaSink? sink = null;
            IMFStreamSink? stream = null;
            IMFPresentationClock? clock = null;
            try
            {
                using var partial = MediaFactory.MFCreateMediaType();
                partial.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Audio);
                partial.Set(MediaTypeAttributeKeys.Subtype, AudioFormatGuids.Pcm);
                reader.SetCurrentMediaType(SourceReaderIndex.FirstAudioStream, partial);
                mediaType = reader.GetCurrentMediaType(SourceReaderIndex.FirstAudioStream);

                MediaFactory.MFCreateAudioRenderer(null, out sink);
                stream = sink.GetStreamSinkByIndex(0);
                stream.MediaTypeHandler.CurrentMediaType = mediaType;

                MediaFactory.MFCreatePresentationClock(out clock);
                IMFPresentationTimeSource timeSource;
                try
                {
                    timeSource = sink.QueryInterface<IMFPresentationTimeSource>();
                }
                catch (Exception)
                {
                    MediaFactory.MFCreateSystemTimeSource(out timeSource);
                }

                clock.TimeSource = timeSource;
                timeSource.Dispose();
                sink.PresentationClock = clock;
                clock.Start(0);
                IMFSimpleAudioVolume? volume = null;
                try
                {
                    volume = sink.QueryInterface<IMFSimpleAudioVolume>();
                }
                catch (Exception)
                {
                    volume = null;
                }

                var speaker = new Speaker(sink, stream, clock, volume);
                sink = null;
                stream = null;
                clock = null;
                return speaker;
            }
            catch (Exception)
            {
                stream?.Dispose();
                clock?.Dispose();
                sink?.Dispose();
                return null;
            }
            finally
            {
                mediaType?.Dispose();
            }
        }

        public void Pump(IMFSourceReader reader, long playedMs, int volume)
        {
            if (_disposed || Ended)
                return;

            ApplyVolume(volume);
            if (_pending is null)
            {
                var sample = reader.ReadSample(
                    SourceReaderIndex.FirstAudioStream,
                    SourceReaderControlFlag.None,
                    out _,
                    out var flags,
                    out var timestamp);
                if (flags.HasFlag(SourceReaderFlag.EndOfStream) || flags.HasFlag(SourceReaderFlag.Error))
                {
                    Ended = true;
                    sample?.Dispose();
                    return;
                }

                if (sample is null)
                    return;

                _pending = sample;
                _pendingStamp = timestamp;
            }

            if (_pendingStamp / 10_000 > playedMs + 250)
                return;

            try
            {
                _stream.ProcessSample(_pending);
            }
            catch (SharpGen.Runtime.SharpGenException exception) when (exception.ResultCode.Code == unchecked((int)0xC00D36B5))
            {
                return;
            }
            catch (Exception)
            {
                Ended = true;
                _pending.Dispose();
                _pending = null;
                return;
            }

            _pending.Dispose();
            _pending = null;
        }

        public void Pause()
        {
            if (_disposed)
                return;

            try
            {
                _clock.Pause();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Continues the presentation clock. After <see cref="Pause"/> the start offset is ignored.
        /// </summary>
        public void Resume()
        {
            if (_disposed || Ended)
                return;

            try
            {
                _clock.Start(0);
            }
            catch (Exception)
            {
            }
        }

        public void Flush()
        {
            _pending?.Dispose();
            _pending = null;
            if (_disposed)
                return;

            try
            {
                _stream.Flush();
            }
            catch (Exception)
            {
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _pending?.Dispose();
            _pending = null;
            try
            {
                _clock.Stop();
            }
            catch (Exception)
            {
            }

            try
            {
                _sink.Shutdown();
            }
            catch (Exception)
            {
            }

            _volumeControl?.Dispose();
            _clock.Dispose();
            _stream.Dispose();
            _sink.Dispose();
        }

        private void ApplyVolume(int volume)
        {
            if (_volumeControl is null || volume == _applied)
                return;

            _volumeControl.MasterVolume = Math.Clamp(volume, 0, 100) / 100f;
            _applied = volume;
        }
    }

    private void ReadFormat(IMFSourceReader reader)
    {
        using var mediaType = reader.GetCurrentMediaType(SourceReaderIndex.FirstVideoStream);
        var packed = mediaType.GetUInt64(MediaTypeAttributeKeys.FrameSize);
        _width = (int)(packed >> 32);
        _height = (int)(packed & 0xFFFFFFFF);
        try
        {
            _stride = unchecked((int)mediaType.GetUInt32(MediaTypeAttributeKeys.DefaultStride));
        }
        catch (Exception)
        {
            _stride = 0;
        }

        if (_stride == 0)
            _stride = _width * 4;
    }

    private static long ReadDuration(IMFSourceReader reader)
    {
        var variant = reader.GetPresentationAttribute(
            SourceReaderIndex.MediaSource,
            PresentationDescriptionAttributeKeys.Duration);
        return Convert.ToInt64(variant.Value) / 10_000;
    }

    private void Publish(IMFSample sample)
    {
        if (_width <= 0 || _height <= 0)
            return;

        using var buffer = sample.ConvertToContiguousBuffer();
        buffer.Lock(out var source, out _, out var length);
        try
        {
            var stride = Math.Abs(_stride);
            var bgra = new byte[stride * _height];
            if (_stride > 0)
            {
                var count = Math.Min(length, bgra.Length);
                Marshal.Copy(source, bgra, 0, count);
            }
            else
            {
                for (var row = 0; row < _height; row++)
                {
                    var from = source + ((_height - 1 - row) * stride);
                    Marshal.Copy(from, bgra, row * stride, Math.Min(stride, length));
                }
            }

            FrameReady?.Invoke(this, new VideoFrame(_width, _height, stride, bgra));
        }
        finally
        {
            buffer.Unlock();
        }
    }

    private static void EnsureStarted()
    {
        if (Interlocked.Increment(ref _startupCount) == 1)
            MediaFactory.MFStartup(false);
    }
}
