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

using System.Globalization;
using System.Runtime.InteropServices;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Plays media through the desktop GStreamer on Linux and delivers BGRA frames.
/// </summary>
public sealed class GStreamerPlayback : IPlaybackService, Adoracion.Core.Media.IDurationProbe
{
    private const string Gst = "libgstreamer-1.0.so.0";
    private const string GstApp = "libgstapp-1.0.so.0";
    private const int FormatTime = 3;
    private const int StateNull = 1;
    private const int StatePaused = 3;
    private const int StatePlaying = 4;
    private const int MessageEos = 1;
    private const int MessageError = 2;
    private const int StateChangeFailure = 0;
    private const int SeekFlush = 1;

    private readonly object _gate = new();
    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _paused;
    private long _seekRequest = -1;
    private long _timeMs;
    private long _durationMs;
    private bool _gotFrame;
    private bool _disposed;
    private volatile int _volume = 100;
    private int _appliedVolume = -1;
    private readonly LevelFeed _levels = new();

    /// <summary>
    /// Gets the extensions the GStreamer adapter reports. Libav covers the library video list, including WebM and FLV.
    /// </summary>
    public static IReadOnlyList<string> SupportedExtensions { get; } =
        MediaClassifier.AudioExtensions.Concat(MediaClassifier.VideoExtensions).ToArray();

    /// <summary>
    /// Gets the last playback error, or null when playback has not failed.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Gets whether the pipeline is in the playing state.
    /// </summary>
    public bool IsPlaying { get; private set; }

    /// <summary>
    /// Gets whether the pipeline reached the end of the stream.
    /// </summary>
    public bool ReachedEnd { get; private set; }

    /// <summary>
    /// Occurs when a video frame has been decoded.
    /// </summary>
    public event EventHandler<VideoFrame>? FrameReady;

    /// <summary>
    /// Occurs when play, pause, stop, an error, or the end of the stream changes playback.
    /// </summary>
    public event EventHandler? PlaybackStateChanged;

    /// <summary>
    /// Occurs when the current stream reaches the end on its own.
    /// </summary>
    public event EventHandler? MediaEnded;

    /// <summary>Gets the levels from the level branch. Pause and stop clear them.</summary>
    public IReadOnlyList<double> VisualizerLevels => _levels.Levels;

    /// <summary>Occurs when <see cref="VisualizerLevels"/> changes.</summary>
    public event EventHandler? VisualizerChanged
    {
        add => _levels.Changed += value;
        remove => _levels.Changed -= value;
    }

    /// <summary>
    /// Turns a missing-plugin or decode failure into a message the caller can show.
    /// </summary>
    /// <param name="nativeMessage">The text from the GStreamer bus, if any.</param>
    /// <returns>A non-empty error.</returns>
    public static string DescribeFailure(string? nativeMessage) =>
        string.IsNullOrWhiteSpace(nativeMessage)
            ? "GStreamer could not play the file."
            : nativeMessage.Trim();

    /// <summary>
    /// Opens <paramref name="filePath"/> and starts the pipeline.
    /// </summary>
    /// <param name="filePath">The media file.</param>
    /// <param name="token">Cancels the wait for the pipeline to start.</param>
    /// <returns>A task that completes when playback has started or failed.</returns>
    public Task PlayAsync(string filePath, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("GStreamer plays media on Linux.");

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
            Name = "GStreamer"
        };
        _thread.Start();
        return opened.Task.WaitAsync(token);
    }

    /// <summary>
    /// Pauses or resumes the pipeline.
    /// </summary>
    public void TogglePlayPause()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsPlaying && !_paused)
            return;

        _paused = !_paused;
        IsPlaying = !_paused;
        if (_paused)
            _levels.Clear();

        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Stops the pipeline.
    /// </summary>
    public void Stop()
    {
        _stop = true;
        _paused = false;
        var thread = _thread;
        _thread = null;
        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
            thread.Join(TimeSpan.FromSeconds(5));

        if (IsPlaying || _timeMs != 0)
        {
            IsPlaying = false;
            _timeMs = 0;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }

        _levels.Clear();
    }

    /// <summary>
    /// Stores the volume. The read loop applies it to the playbin as a fraction of full scale.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    public void SetVolume(int volume) => _volume = Math.Clamp(volume, 0, 100);

    /// <summary>
    /// Gets the volume last passed to <see cref="SetVolume"/>.
    /// </summary>
    public int Volume => _volume;

    /// <summary>
    /// Builds the playbin description. Audio goes to the desktop sink, and video frames go to the appsink.
    /// </summary>
    /// <param name="absoluteUri">The file URI.</param>
    /// <param name="volume">The volume from 0 to 100.</param>
    /// <returns>The pipeline description.</returns>
    public static string LaunchDescription(string absoluteUri, int volume)
    {
        var level = (Math.Clamp(volume, 0, 100) / 100d).ToString("0.00", CultureInfo.InvariantCulture);
        // The tee keeps autoaudiosink. leaky=downstream drops the meter's old buffer so a slow read cannot block the speakers.
        return "playbin uri=\"" + absoluteUri + "\" volume=" + level
            + " audio-sink=\"tee name=t ! queue ! autoaudiosink t. ! queue max-size-buffers=1 max-size-time=0 max-size-bytes=0 leaky=downstream ! audioconvert ! audioresample ! appsink name=level emit-signals=false sync=false max-buffers=1 drop=true caps=audio/x-raw,format=F32LE,channels=1,rate=8000\""
            + " video-sink=\"appsink name=videosink sync=true max-buffers=1 drop=true caps=video/x-raw,format=BGRA\"";
    }

    /// <summary>
    /// A missing picture is a failure only when the playhead never moves. Audio has no frames.
    /// </summary>
    /// <param name="gotFrame">True after the appsink delivered a frame.</param>
    /// <param name="positionMs">The playhead in milliseconds.</param>
    /// <param name="waited">How long playback has been waiting for a frame.</param>
    /// <returns>True when playback should stop.</returns>
    public static bool PictureStallIsFatal(bool gotFrame, long positionMs, TimeSpan waited) =>
        !gotFrame && waited >= TimeSpan.FromSeconds(8) && positionMs <= 0;

    /// <summary>
    /// Gets the current position in milliseconds.
    /// </summary>
    /// <returns>The playhead.</returns>
    public long GetTime() => Interlocked.Read(ref _timeMs);

    /// <summary>
    /// Asks the read loop to seek to <paramref name="time"/> milliseconds.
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
    /// Reads the duration. Off Linux this returns null and does not load GStreamer.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The duration in milliseconds, or null.</returns>
    public Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return Task.FromResult<long?>(null);

        return Task.Run(() => QueryDuration(path), cancellationToken);
    }

    private static long? QueryDuration(string path)
    {
        gst_init(IntPtr.Zero, IntPtr.Zero);
        var uri = new Uri(Path.GetFullPath(path)).AbsoluteUri;
        var pipeline = gst_parse_launch(
            $"playbin uri=\"{uri}\" audio-sink=fakesink video-sink=fakesink",
            out var parseError);
        if (parseError != IntPtr.Zero)
            g_error_free(parseError);
        if (pipeline == IntPtr.Zero)
            return null;

        try
        {
            if (gst_element_set_state(pipeline, StatePaused) == StateChangeFailure)
                return null;

            gst_element_get_state(pipeline, out _, out _, 5_000_000_000);
            if (!gst_element_query_duration(pipeline, FormatTime, out var durationNs) || durationNs <= 0)
                return null;

            return durationNs / 1_000_000;
        }
        finally
        {
            gst_element_set_state(pipeline, StateNull);
            gst_object_unref(pipeline);
        }
    }

    /// <summary>
    /// Stops the pipeline.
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
        var pipeline = IntPtr.Zero;
        var bus = IntPtr.Zero;
        var sink = IntPtr.Zero;
        var levelSink = IntPtr.Zero;
        try
        {
            gst_init(IntPtr.Zero, IntPtr.Zero);
            var uri = new Uri(Path.GetFullPath(filePath)).AbsoluteUri;
            var description = LaunchDescription(uri, _volume);
            _appliedVolume = _volume;
            pipeline = gst_parse_launch(description, out var parseError);
            if (pipeline == IntPtr.Zero || parseError != IntPtr.Zero)
            {
                Fail(DescribeFailure(ReadGError(parseError)), opened);
                if (pipeline != IntPtr.Zero)
                    gst_object_unref(pipeline);
                pipeline = IntPtr.Zero;
                return;
            }

            bus = gst_element_get_bus(pipeline);
            var change = gst_element_set_state(pipeline, StatePlaying);
            if (change == StateChangeFailure)
            {
                Fail(DescribeFailure(PullError(bus)), opened);
                return;
            }

            gst_element_get_state(pipeline, out _, out _, 5_000_000_000);
            if (gst_element_query_duration(pipeline, FormatTime, out var durationNs) && durationNs > 0)
                Interlocked.Exchange(ref _durationMs, durationNs / 1_000_000);

            IsPlaying = true;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            opened.TrySetResult();

            var started = DateTime.UtcNow;
            while (!_stop)
            {
                var (ended, errorText) = PollBus(bus);
                if (errorText is not null)
                {
                    Fail(DescribeFailure(errorText), opened);
                    return;
                }

                if (ended)
                {
                    _levels.Clear();
                    IsPlaying = false;
                    ReachedEnd = true;
                    PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
                    MediaEnded?.Invoke(this, EventArgs.Empty);
                    return;
                }

                if (_paused)
                {
                    _levels.Clear();
                    var pausedAt = DateTime.UtcNow;
                    gst_element_set_state(pipeline, StatePaused);
                    while (_paused && !_stop)
                        Thread.Sleep(15);
                    started += DateTime.UtcNow - pausedAt;
                    if (_stop)
                        break;

                    gst_element_set_state(pipeline, StatePlaying);
                }

                ApplyVolume(pipeline);
                var seek = Interlocked.Exchange(ref _seekRequest, -1);
                if (seek >= 0)
                    gst_element_seek_simple(pipeline, FormatTime, SeekFlush, seek * 1_000_000);
                else if (gst_element_query_position(pipeline, FormatTime, out var positionNs))
                    Interlocked.Exchange(ref _timeMs, Math.Max(0, positionNs / 1_000_000));

                // Playbin adds its sinks to the playsink bin only after it starts prerolling, so the lookup waits for that.
                if (sink == IntPtr.Zero)
                    sink = gst_bin_get_by_name(pipeline, "videosink");

                if (levelSink == IntPtr.Zero)
                    levelSink = gst_bin_get_by_name(pipeline, "level");

                PullLevels(levelSink);

                // A blocking pull holds this loop inside the videosink. The meter is not read again until it returns,
                // and a full queue on that branch then stops the tee while the speakers still have a few seconds buffered.
                var sample = sink == IntPtr.Zero ? IntPtr.Zero : gst_app_sink_try_pull_sample(sink, 0);
                if (sample == IntPtr.Zero)
                {
                    if (PictureStallIsFatal(_gotFrame, GetTime(), DateTime.UtcNow - started))
                    {
                        Fail(DescribeFailure("GStreamer produced no frames."), opened);
                        return;
                    }

                    Thread.Sleep(15);
                    continue;
                }

                try
                {
                    Publish(sample);
                }
                finally
                {
                    gst_sample_unref(sample);
                }
            }
        }
        catch (Exception exception)
        {
            Fail(DescribeFailure(exception.Message), opened);
        }
        finally
        {
            if (levelSink != IntPtr.Zero)
                gst_object_unref(levelSink);

            if (sink != IntPtr.Zero)
                gst_object_unref(sink);

            _levels.Clear();
            if (bus != IntPtr.Zero)
                gst_object_unref(bus);
            if (pipeline != IntPtr.Zero)
            {
                gst_element_set_state(pipeline, StateNull);
                gst_object_unref(pipeline);
            }
        }
    }

    private void ApplyVolume(IntPtr pipeline)
    {
        var volume = _volume;
        if (pipeline == IntPtr.Zero || volume == _appliedVolume)
            return;

        gst_util_set_object_arg(pipeline, "volume", (volume / 100d).ToString("0.00", CultureInfo.InvariantCulture));
        _appliedVolume = volume;
    }

    private void Fail(string message, TaskCompletionSource opened)
    {
        Error = message;
        IsPlaying = false;
        opened.TrySetException(new InvalidOperationException(message));
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Publish(IntPtr sample)
    {
        var caps = gst_sample_get_caps(sample);
        var structure = gst_caps_get_structure(caps, 0);
        if (!gst_structure_get_int(structure, "width", out var width) || width <= 0)
            return;
        if (!gst_structure_get_int(structure, "height", out var height) || height <= 0)
            return;

        var buffer = gst_sample_get_buffer(sample);
        var size = (int)gst_buffer_get_size(buffer);
        if (size <= 0)
            return;

        var bgra = new byte[size];
        gst_buffer_extract(buffer, 0, bgra, (nuint)size);
        var stride = size / height;
        if (stride <= 0)
            return;

        FrameReady?.Invoke(this, new VideoFrame(width, height, stride, bgra));
        _gotFrame = true;
    }

    private void PullLevels(IntPtr sink)
    {
        if (sink == IntPtr.Zero || _paused)
            return;

        var sample = gst_app_sink_try_pull_sample(sink, 0);
        if (sample == IntPtr.Zero)
            return;

        try
        {
            var buffer = gst_sample_get_buffer(sample);
            var size = (int)gst_buffer_get_size(buffer);
            if (size < 256)
                return;

            var bytes = new byte[size];
            gst_buffer_extract(buffer, 0, bytes, (nuint)size);
            var floats = MemoryMarshal.Cast<byte, float>(bytes);
            _levels.Publish(AudioMeter.Measure(floats, 1, 8000));
        }
        catch (Exception)
        {
            // The speakers are on the other branch. A meter failure must not stop them.
        }
        finally
        {
            gst_sample_unref(sample);
        }
    }

    private static string? PullError(IntPtr bus) => PollBus(bus).Error;

    // gst_bus_pop_filtered drops every message outside the mask, so errors and end of stream are read in one call.
    private static (bool Ended, string? Error) PollBus(IntPtr bus)
    {
        if (bus == IntPtr.Zero)
            return (false, null);

        var message = gst_bus_pop_filtered(bus, MessageEos | MessageError);
        if (message == IntPtr.Zero)
            return (false, null);

        try
        {
            if (Marshal.PtrToStructure<GstMessageHeader>(message).Type == MessageEos)
                return (true, null);

            gst_message_parse_error(message, out var error, out var debug);
            var text = ReadGError(error);
            if (debug != IntPtr.Zero)
                g_free(debug);
            return (false, text ?? DescribeFailure(null));
        }
        finally
        {
            gst_message_unref(message);
        }
    }

    private static string? ReadGError(IntPtr error)
    {
        if (error == IntPtr.Zero)
            return null;

        try
        {
            var value = Marshal.PtrToStructure<GError>(error);
            return value.Message == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(value.Message);
        }
        finally
        {
            g_error_free(error);
        }
    }

    // Mirrors the GstMiniObject header that starts every GstMessage, followed by GST_MESSAGE_TYPE.
    [StructLayout(LayoutKind.Sequential)]
    private struct GstMessageHeader
    {
        public nuint GType;
        public int RefCount;
        public int LockState;
        public uint Flags;
        public IntPtr Copy;
        public IntPtr Dispose;
        public IntPtr Free;
        public uint PrivUint;
        public IntPtr PrivPointer;
        public int Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GError
    {
        public uint Domain;
        public int Code;
        public IntPtr Message;
    }

    [DllImport(Gst)]
    private static extern void gst_init(IntPtr argc, IntPtr argv);

    [DllImport(Gst)]
    private static extern void gst_util_set_object_arg(IntPtr element, string name, string value);

    [DllImport(Gst)]
    private static extern IntPtr gst_parse_launch(string pipeline, out IntPtr error);

    [DllImport(Gst)]
    private static extern int gst_element_set_state(IntPtr element, int state);

    [DllImport(Gst)]
    private static extern int gst_element_get_state(IntPtr element, out int state, out int pending, ulong timeout);

    [DllImport(Gst)]
    private static extern IntPtr gst_element_get_bus(IntPtr element);

    [DllImport(Gst)]
    private static extern IntPtr gst_bin_get_by_name(IntPtr bin, string name);

    [DllImport(Gst)]
    private static extern bool gst_element_query_duration(IntPtr element, int format, out long duration);

    [DllImport(Gst)]
    private static extern bool gst_element_query_position(IntPtr element, int format, out long position);

    [DllImport(Gst)]
    private static extern bool gst_element_seek_simple(IntPtr element, int format, int flags, long position);

    [DllImport(Gst)]
    private static extern IntPtr gst_bus_pop_filtered(IntPtr bus, int types);

    [DllImport(Gst)]
    private static extern void gst_message_parse_error(IntPtr message, out IntPtr error, out IntPtr debug);

    [DllImport(Gst)]
    private static extern void gst_message_unref(IntPtr message);

    [DllImport(Gst)]
    private static extern IntPtr gst_sample_get_caps(IntPtr sample);

    [DllImport(Gst)]
    private static extern IntPtr gst_sample_get_buffer(IntPtr sample);

    [DllImport(Gst)]
    private static extern void gst_sample_unref(IntPtr sample);

    [DllImport(Gst)]
    private static extern IntPtr gst_caps_get_structure(IntPtr caps, uint index);

    [DllImport(Gst)]
    private static extern bool gst_structure_get_int(IntPtr structure, string field, out int value);

    [DllImport(Gst)]
    private static extern nuint gst_buffer_get_size(IntPtr buffer);

    [DllImport(Gst)]
    private static extern nuint gst_buffer_extract(IntPtr buffer, nuint offset, byte[] dest, nuint size);

    [DllImport(Gst)]
    private static extern void gst_object_unref(IntPtr obj);

    [DllImport(GstApp)]
    private static extern IntPtr gst_app_sink_try_pull_sample(IntPtr appsink, ulong timeout);

    [DllImport(GstApp)]
    private static extern bool gst_app_sink_is_eos(IntPtr appsink);

    [DllImport("libglib-2.0.so.0")]
    private static extern void g_error_free(IntPtr error);

    [DllImport("libglib-2.0.so.0")]
    private static extern void g_free(IntPtr memory);
}
