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

using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Services;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Plays through the native engine, or through LibVLC when that saved choice is available.
/// </summary>
public sealed class EnginePlayback : IPlaybackService, IDurationProbe
{
    private readonly Lazy<ISettingsStore> _settings;
    private readonly IEngineAvailability _availability;
    private readonly ILoggingService _logger;
    private IPlaybackService? _engine;
    private MediaEngineKind? _active;
    private int _volume = 80;
    private bool _disposed;

    /// <summary>
    /// Creates the selector. Settings are read when playback starts.
    /// </summary>
    /// <param name="settings">The settings store, created on first use.</param>
    /// <param name="availability">Whether LibVLC can start.</param>
    /// <param name="logger">The log used by the LibVLC adapter.</param>
    public EnginePlayback(Lazy<ISettingsStore> settings, IEngineAvailability availability, ILoggingService logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _availability = availability ?? throw new ArgumentNullException(nameof(availability));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Occurs when the active engine delivers a frame.
    /// </summary>
    public event EventHandler<VideoFrame>? FrameReady;

    /// <summary>
    /// Gets whether the active engine is playing.
    /// </summary>
    public bool IsPlaying => _engine?.IsPlaying ?? false;

    /// <summary>
    /// Occurs when the active engine changes playback state.
    /// </summary>
    public event EventHandler? PlaybackStateChanged;

    /// <summary>
    /// Occurs when the active engine finishes playing the current media on its own.
    /// </summary>
    public event EventHandler? MediaEnded;

    /// <summary>Gets the levels from the active engine.</summary>
    public IReadOnlyList<double> VisualizerLevels => _engine?.VisualizerLevels ?? [];

    /// <summary>Occurs when the active engine publishes new levels.</summary>
    public event EventHandler? VisualizerChanged;

    /// <summary>
    /// Reads the saved engine without changing it.
    /// </summary>
    /// <returns>The choice for this start.</returns>
    public EngineChoice ReadChoice() => new(_settings.Value, _availability);

    /// <summary>
    /// Gets the engine prepared for playback. A duration probe does not replace it. The next play does, when the saved choice changed.
    /// </summary>
    internal MediaEngineKind? ActiveKind => _active;

    /// <summary>
    /// Starts the chosen engine. A choice saved since the last play replaces the engine that a duration probe may already have opened.
    /// </summary>
    /// <param name="filePath">The media file.</param>
    /// <param name="token">Cancels the wait for the engine to open.</param>
    /// <returns>The engine's play task.</returns>
    public async Task PlayAsync(string filePath, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureEngine(followChoice: true);
        await _engine!.PlayAsync(filePath, token);
        if (_engine is MediaFoundationPlayback { AudioError: { } audioError })
            _logger.Log("Audio unavailable for " + filePath + ": " + audioError);

        NowPlayingChanged?.Invoke(this, filePath);
    }

    /// <summary>
    /// Occurs with the path once the engine has opened the item, and with null after <see cref="Stop"/>.
    /// </summary>
    public event EventHandler<string?>? NowPlayingChanged;

    /// <summary>
    /// Pauses or resumes the active engine.
    /// </summary>
    public void TogglePlayPause() => _engine?.TogglePlayPause();

    /// <summary>
    /// Stops the active engine.
    /// </summary>
    public void Stop()
    {
        _engine?.Stop();
        NowPlayingChanged?.Invoke(this, null);
    }

    /// <summary>
    /// Stores the volume and forwards it when an engine exists.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    public void SetVolume(int volume)
    {
        _volume = volume;
        _engine?.SetVolume(volume);
    }

    /// <summary>
    /// Gets the volume last passed to <see cref="SetVolume"/>.
    /// </summary>
    public int Volume => _volume;

    /// <summary>
    /// Gets the playhead from the active engine.
    /// </summary>
    /// <returns>The position in milliseconds.</returns>
    public long GetTime() => _engine?.GetTime() ?? 0;

    /// <summary>
    /// Seeks the active engine.
    /// </summary>
    /// <param name="time">The position in milliseconds.</param>
    public void SetTime(long time) => _engine?.SetTime(time);

    /// <summary>
    /// Gets the duration from the active engine.
    /// </summary>
    /// <returns>The duration in milliseconds.</returns>
    public long GetDuration() => _engine?.GetDuration() ?? 0;

    /// <summary>
    /// Reads the length through the active engine without starting playback of that file.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The duration in milliseconds, or null.</returns>
    public Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
    {
        EnsureEngine(followChoice: false);
        return _engine is IDurationProbe probe
            ? probe.TryGetDurationAsync(path, cancellationToken)
            : Task.FromResult<long?>(null);
    }

    /// <summary>
    /// Stops and releases the active engine.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ReleaseEngine();
    }

    /// <summary>
    /// Opens an engine on first use. Playback replaces it when the saved choice changed. A duration probe keeps the one already open, so reading lengths does not stop the current item.
    /// </summary>
    /// <param name="followChoice">True when the saved choice should replace the open engine.</param>
    private void EnsureEngine(bool followChoice)
    {
        var kind = ReadChoice().Active;
        if (_engine is not null && (!followChoice || _active == kind))
            return;

        ReleaseEngine();
        if (kind == MediaEngineKind.LibVlc && AttachLibVlc())
            _active = MediaEngineKind.LibVlc;
        else
        {
            if (kind == MediaEngineKind.LibVlc)
                _logger.Log("LibVLC did not start. Using the native engine.");

            AttachNative();
            _active = MediaEngineKind.Native;
        }

        _engine!.VisualizerChanged += OnVisualizer;
        _engine.MediaEnded += OnMediaEnded;
        _engine.SetVolume(_volume);
    }

    private void OnVisualizer(object? sender, EventArgs args) => VisualizerChanged?.Invoke(this, EventArgs.Empty);

    private void OnMediaEnded(object? sender, EventArgs args) => MediaEnded?.Invoke(this, EventArgs.Empty);

    private bool AttachLibVlc()
    {
        var libVlc = new PlaybackService(_logger);
        libVlc.InitializeCore();
        libVlc.CreateMediaPlayer();
        if (libVlc.GetLibVlcPlayer() is null)
        {
            libVlc.Dispose();
            return false;
        }

        libVlc.FrameReady += OnFrame;
        libVlc.PlaybackStateChanged += OnState;
        _engine = libVlc;
        return true;
    }

    private void AttachNative()
    {
        if (OperatingSystem.IsWindows())
        {
            var native = new MediaFoundationPlayback();
            native.AudioFailed += OnAudioFailed;
            native.FrameReady += OnFrame;
            native.PlaybackStateChanged += OnState;
            _engine = native;
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            var native = new GStreamerPlayback();
            native.FrameReady += OnFrame;
            native.PlaybackStateChanged += OnState;
            _engine = native;
            return;
        }

        throw new PlatformNotSupportedException("The native engine runs on Windows and Linux.");
    }

    private void OnAudioFailed(object? sender, string message) => _logger.Log("Audio failed: " + message);

    private void ReleaseEngine()
    {
        if (_engine is not null)
        {
            _engine.VisualizerChanged -= OnVisualizer;
            _engine.MediaEnded -= OnMediaEnded;
        }

        switch (_engine)
        {
            case PlaybackService libVlc:
                libVlc.FrameReady -= OnFrame;
                libVlc.PlaybackStateChanged -= OnState;
                break;
            case MediaFoundationPlayback mediaFoundation:
                mediaFoundation.AudioFailed -= OnAudioFailed;
                mediaFoundation.FrameReady -= OnFrame;
                mediaFoundation.PlaybackStateChanged -= OnState;
                break;
            case GStreamerPlayback gstreamer:
                gstreamer.FrameReady -= OnFrame;
                gstreamer.PlaybackStateChanged -= OnState;
                break;
        }

        _engine?.Dispose();
        _engine = null;
        _active = null;
    }

    private void OnFrame(object? sender, VideoFrame frame)
    {
        var requested = string.Equals(
            _settings.Value.GetSetting(SettingKeys.CapVideo720, "false"),
            "true",
            StringComparison.OrdinalIgnoreCase);
        FrameReady?.Invoke(this, VideoMemoryBudget.Cap(frame, requested: requested));
    }

    private void OnState(object? sender, EventArgs args) => PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
}
