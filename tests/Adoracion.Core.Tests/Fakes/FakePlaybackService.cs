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

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core.Interfaces;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Records playback calls so tests can run without a media engine.
/// </summary>
public sealed class FakePlaybackService : IPlaybackService
{
    private readonly List<string> _calls = new();
    private bool _disposed;

    /// <summary>
    /// Gets the recorded call names in order.
    /// </summary>
    public IReadOnlyList<string> Calls => _calls;

    /// <summary>
    /// Gets a value indicating whether playback is treated as running.
    /// </summary>
    public bool IsPlaying { get; private set; }

    /// <summary>
    /// Gets the last volume passed to <see cref="SetVolume"/>.
    /// </summary>
    public int Volume { get; private set; }

    /// <summary>
    /// Gets or sets the duration returned by <see cref="GetDuration"/>.
    /// </summary>
    public long Duration { get; set; }

    /// <summary>
    /// Occurs when play, pause, or stop changes the recorded state.
    /// </summary>
    public event EventHandler? PlaybackStateChanged;

    /// <summary>
    /// Occurs when simulated playback reaches the end of the current item.
    /// </summary>
    public event EventHandler? MediaEnded;

    /// <summary>
    /// Simulates an engine finishing the current item on its own.
    /// </summary>
    public void SimulateEndOfMedia()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IsPlaying = false;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        MediaEnded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Records a play request for <paramref name="filePath"/>.
    /// </summary>
    /// <param name="filePath">The media path the caller asked to play.</param>
    /// <param name="token">Cancels the call before it is recorded.</param>
    /// <returns>A completed task.</returns>
    public Task PlayAsync(string filePath, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        token.ThrowIfCancellationRequested();
        _calls.Add("play:" + filePath);
        IsPlaying = true;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        NowPlayingChanged?.Invoke(this, filePath);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Records pause when playback is running, and play otherwise.
    /// </summary>
    public void TogglePlayPause()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsPlaying)
        {
            _calls.Add("pause");
            IsPlaying = false;
            _levels = [];
            VisualizerChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _calls.Add("play");
            IsPlaying = true;
        }

        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Records a stop and clears the playing flag.
    /// </summary>
    public void Stop()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _calls.Add("stop");
        IsPlaying = false;
        _levels = [];
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        VisualizerChanged?.Invoke(this, EventArgs.Empty);
        NowPlayingChanged?.Invoke(this, null);
    }

    /// <summary>
    /// Records the requested volume.
    /// </summary>
    /// <param name="volume">The volume the caller set.</param>
    public void SetVolume(int volume)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Volume = volume;
        _calls.Add("volume:" + volume.ToString());
    }

    /// <summary>
    /// Gets the position last passed to <see cref="SetTime"/>.
    /// </summary>
    /// <returns>The recorded position in milliseconds.</returns>
    public long GetTime()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Time;
    }

    /// <summary>
    /// Records a seek to <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The position in milliseconds.</param>
    public void SetTime(long time)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Time = time;
        _calls.Add("seek:" + time.ToString());
    }

    /// <summary>
    /// Gets the duration configured on this fake.
    /// </summary>
    /// <returns>The duration in milliseconds.</returns>
    public long GetDuration()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Duration;
    }

    /// <summary>
    /// Gets or sets the playback position in milliseconds. Setting this does not record a seek.
    /// </summary>
    public long Time { get; set; }

    private double[] _levels = [];

    /// <summary>Gets the visualizer bars. Stop clears them.</summary>
    public IReadOnlyList<double> VisualizerLevels => _levels;

    /// <summary>Occurs with the path when play starts, and with null on stop.</summary>
    public event EventHandler<string?>? NowPlayingChanged;

    /// <summary>Occurs when the bars change.</summary>
    public event EventHandler? VisualizerChanged;

    /// <summary>
    /// Stores bar levels without opening an audio device.
    /// </summary>
    /// <param name="levels">Levels from 0 to 1.</param>
    public void SetVisualizerLevels(IReadOnlyList<double> levels)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _levels = levels?.ToArray() ?? [];
        VisualizerChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Stops recording further calls.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
    }
}
