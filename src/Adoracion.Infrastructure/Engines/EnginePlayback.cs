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
    /// Reads the saved engine without changing it.
    /// </summary>
    /// <returns>The choice for this start.</returns>
    public EngineChoice ReadChoice() => new(_settings.Value, _availability);

    /// <summary>
    /// Starts the chosen engine.
    /// </summary>
    /// <param name="filePath">The media file.</param>
    /// <param name="token">Cancels the wait for the engine to open.</param>
    /// <returns>The engine's play task.</returns>
    public async Task PlayAsync(string filePath, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureEngine();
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
        EnsureEngine();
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
        _engine?.Dispose();
        _engine = null;
    }

    private void EnsureEngine()
    {
        if (_engine is not null)
            return;

        var choice = ReadChoice();
        if (choice.Active == MediaEngineKind.LibVlc)
        {
            var libVlc = new PlaybackService(_logger);
            libVlc.InitializeCore();
            libVlc.CreateMediaPlayer();
            libVlc.FrameReady += OnFrame;
            libVlc.PlaybackStateChanged += OnState;
            _engine = libVlc;
        }
        else if (OperatingSystem.IsWindows())
        {
            var native = new MediaFoundationPlayback();
            native.AudioFailed += (_, message) => _logger.Log("Audio failed: " + message);
            native.FrameReady += OnFrame;
            native.PlaybackStateChanged += OnState;
            _engine = native;
        }
        else if (OperatingSystem.IsLinux())
        {
            var native = new GStreamerPlayback();
            native.FrameReady += OnFrame;
            native.PlaybackStateChanged += OnState;
            _engine = native;
        }
        else
        {
            throw new PlatformNotSupportedException("The native engine runs on Windows and Linux.");
        }

        _engine.SetVolume(_volume);
    }

    private void OnFrame(object? sender, VideoFrame frame) => FrameReady?.Invoke(this, frame);

    private void OnState(object? sender, EventArgs args) => PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
}
