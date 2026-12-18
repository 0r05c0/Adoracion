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
    private int _visibleWidth;
    private int _visibleHeight;
    private bool _disposed;
    private volatile int _volume = 100;
    private volatile MediaFoundationAudio? _audio;
    private readonly LevelFeed _levels = new();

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
    /// Gets why the audio of the current item could not play, or null when it plays or the item has no audio.
    /// </summary>
    public string? AudioError { get; private set; }

    /// <summary>
    /// Occurs with a message when the audio of the current item fails. The picture keeps playing.
    /// </summary>
    public event EventHandler<string>? AudioFailed;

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
    /// Occurs when the current stream reaches the end on its own.
    /// </summary>
    public event EventHandler? MediaEnded;

    /// <summary>Gets the levels read in front of the audio renderer. Pause and stop clear them.</summary>
    public IReadOnlyList<double> VisualizerLevels => _levels.Levels;

    /// <summary>Occurs when <see cref="VisualizerLevels"/> changes.</summary>
    public event EventHandler? VisualizerChanged
    {
        add => _levels.Changed += value;
        remove => _levels.Changed -= value;
    }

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
        AudioError = null;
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
        if (ReachedEnd || (_reader is null && !IsPlaying))
            return;

        _paused = !_paused;
        IsPlaying = !_paused;
        if (_paused)
            _levels.Clear();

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

        _levels.Clear();
    }

    /// <summary>
    /// Stores the volume and applies it to the audio renderer. The renderer takes 0 to 100 as a fraction of full scale.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    public void SetVolume(int volume)
    {
        _volume = Math.Clamp(volume, 0, 100);
        _audio?.SetVolume(_volume);
    }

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
        MediaFoundationAudio? audio = null;
        try
        {
            EnsureStarted();
            using var attributes = MediaFactory.MFCreateAttributes(1);
            attributes.Set(SourceReaderAttributeKeys.EnableVideoProcessing, 1u);
            var reader = MediaFactory.MFCreateSourceReaderFromURL(filePath, attributes);
            lock (_gate)
                _reader = reader;

            var hasVideo = TrySelectVideo(reader);
            if (hasVideo)
                DeselectAudio(reader);

            audio = MediaFoundationAudio.TryOpen(filePath, out var audioError);
            AudioError = audioError;
            if (!hasVideo && audio is null)
                throw new InvalidOperationException(audioError ?? "The file has no audio or video Media Foundation can play.");

            if (hasVideo)
                ReadFormat(reader);
            Interlocked.Exchange(ref _durationMs, ReadDuration(reader));

            if (audio is not null)
            {
                audio.Failed += OnAudioFailed;
                audio.LevelsMeasured += OnLevels;
            }

            audio?.SetVolume(_volume);
            _audio = audio;
            audio?.Start(0);
            IsPlaying = true;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            opened.TrySetResult();

            var clock = System.Diagnostics.Stopwatch.StartNew();
            var origin = 0L;
            var onAudioClock = false;
            var lastAudio = 0L;

            // The audio renderer's clock is the master while it runs. If it never starts, or the audio ends first,
            // the picture goes on with the stopwatch from where the audio was.
            long Playhead()
            {
                if (audio is { Running: true })
                {
                    var position = audio.PositionMs;
                    if (position > 0 || onAudioClock)
                    {
                        onAudioClock = true;
                        lastAudio = position;
                        return position;
                    }

                    if (clock.ElapsedMilliseconds < 1500)
                        return origin + clock.ElapsedMilliseconds;
                }

                if (onAudioClock)
                {
                    onAudioClock = false;
                    origin = lastAudio;
                    clock.Restart();
                }

                return origin + clock.ElapsedMilliseconds;
            }

            void Tick() => audio?.Update();

            var videoEnded = !hasVideo;
            while (!_stop && !videoEnded)
            {
                HoldWhilePaused(clock, audio);
                if (_stop)
                    break;

                var seek = Interlocked.Exchange(ref _seekRequest, -1);
                if (seek >= 0)
                {
                    reader.SetCurrentPosition(seek * 10_000);
                    audio?.Seek(seek);
                    origin = seek;
                    clock.Restart();
                }

                Tick();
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
                WaitUntil(() => Playhead() >= mediaMs, Tick);
            }

            // Let the audio finish after the picture ends, and play files that have no picture.
            while (!_stop && audio is not null && !audio.Ended)
            {
                HoldWhilePaused(clock, audio);
                if (_stop)
                    break;

                var seek = Interlocked.Exchange(ref _seekRequest, -1);
                if (seek >= 0)
                {
                    audio.Seek(seek);
                    origin = seek;
                    clock.Restart();
                }

                if (!hasVideo)
                    Interlocked.Exchange(ref _timeMs, audio.PositionMs);
                Tick();
                Thread.Sleep(15);
            }

            if (audio?.Error is { } failure)
                AudioError ??= failure;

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
            if (audio is not null)
                audio.LevelsMeasured -= OnLevels;

            _audio = null;
            audio?.Dispose();
            _levels.Clear();
        }
    }

    private void OnLevels(double[] levels)
    {
        if (levels.Length == 0)
            _levels.Clear();
        else
            _levels.Publish(levels);
    }

    private void OnAudioFailed(object? sender, string message)
    {
        AudioError ??= message;
        AudioFailed?.Invoke(this, message);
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

    /// <summary>
    /// Leaves audio to the media session. A file with no audio stream reports an invalid stream number, which is not an error.
    /// </summary>
    private static void DeselectAudio(IMFSourceReader reader)
    {
        try
        {
            reader.SetStreamSelection(SourceReaderIndex.FirstAudioStream, false);
        }
        catch (Exception)
        {
        }
    }

    private void Finish()
    {
        IsPlaying = false;
        ReachedEnd = true;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        MediaEnded?.Invoke(this, EventArgs.Empty);
    }

    private void WaitUntil(Func<bool> due, Action whileWaiting)
    {
        while (!_stop && !_paused && Interlocked.Read(ref _seekRequest) < 0 && !due())
        {
            whileWaiting();
            Thread.Sleep(5);
        }
    }

    /// <summary>
    /// Freezes the playhead and the audio session until playback resumes.
    /// </summary>
    private void HoldWhilePaused(System.Diagnostics.Stopwatch clock, MediaFoundationAudio? audio)
    {
        if (!_paused)
            return;

        clock.Stop();
        audio?.Pause();
        while (_paused && !_stop)
            Thread.Sleep(15);

        if (_stop)
            return;

        clock.Start();
        audio?.Resume();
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

        var (displayWidth, displayHeight) = ReadDisplaySize(reader, mediaType);
        (_visibleWidth, _visibleHeight) = VideoPadding.Visible(_width, _height, displayWidth, displayHeight);
    }

    // The decoder pads the frame to a block size. The file declares the picture size as an aperture. The coded frame size is the padded buffer, so it is not used as the picture size.
    private static (int Width, int Height) ReadDisplaySize(IMFSourceReader reader, IMFMediaType output)
    {
        if (TryReadAperture(output, out var size))
            return size;

        try
        {
            using var native = reader.GetNativeMediaType(SourceReaderIndex.FirstVideoStream, 0);
            if (TryReadAperture(native, out size))
                return size;
        }
        catch (Exception)
        {
        }

        return (0, 0);
    }

    /// <summary>
    /// Reads an <c>MFVideoArea</c> blob. The picture size starts at byte 8.
    /// </summary>
    /// <param name="blob">The aperture, or null.</param>
    /// <returns>The picture size, or zeros when the blob is not an aperture.</returns>
    internal static (int Width, int Height) ApertureSize(byte[]? blob)
    {
        if (blob is null || blob.Length < 16)
            return (0, 0);

        var width = (int)BitConverter.ToUInt32(blob, 8);
        var height = (int)BitConverter.ToUInt32(blob, 12);
        return width > 0 && height > 0 ? (width, height) : (0, 0);
    }

    private static bool TryReadAperture(IMFMediaType mediaType, out (int Width, int Height) size)
    {
        foreach (var key in new[] { MediaTypeAttributeKeys.MinimumDisplayAperture, MediaTypeAttributeKeys.GeometricAperture })
        {
            try
            {
                size = ApertureSize(mediaType.GetBlob(key));
                if (size.Width > 0 && size.Height > 0)
                    return true;
            }
            catch (Exception)
            {
            }
        }

        size = default;
        return false;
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

            var width = _visibleWidth > 0 ? _visibleWidth : _width;
            var height = _visibleHeight > 0 ? _visibleHeight : _height;
            if (height < _height)
                bgra = bgra.AsSpan(0, stride * height).ToArray();

            FrameReady?.Invoke(this, new VideoFrame(width, height, stride, bgra));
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
