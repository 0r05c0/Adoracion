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
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;

namespace Adoracion.Core.Playback;

/// <summary>
/// Fades the next item by calling <see cref="IPlaybackService.SetVolume"/>. It does not listen to the engine.
/// </summary>
public sealed class Crossfade
{
    private readonly IPlaybackService _playback;
    private readonly ISettingsStore _settings;
    private readonly IPlaybackClock _clock;
    private CancellationTokenSource _playCancel = new();
    private Action? _beforePlay;
    private int[] _steps = [];
    private int _index;
    private int _target;
    private int _generation;
    private bool _running;
    private bool _active;
    private bool _fadedOut;
    private TaskCompletionSource? _rampDone;

    /// <summary>
    /// Creates the fade.
    /// </summary>
    /// <param name="playback">The playback port.</param>
    /// <param name="settings">The store that holds the crossfade switch and the forward skip.</param>
    /// <param name="clock">Advances one volume step per tick.</param>
    public Crossfade(IPlaybackService playback, ISettingsStore settings, IPlaybackClock clock)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>
    /// Gets the default forward skip, in milliseconds, when <see cref="SettingKeys.CrossfadeForward"/> is missing or unreadable.
    /// Recordings often open with silence, and the fade would otherwise rise over that gap.
    /// </summary>
    public const long OpeningSkipMs = 3_000;

    /// <summary>
    /// Gets the shortest forward skip the playback page can store, in milliseconds. Zero keeps the new item at its start.
    /// </summary>
    public const long ForwardMinimumMs = 0;

    /// <summary>
    /// Gets the longest forward skip the playback page can store, in milliseconds.
    /// </summary>
    public const long ForwardMaximumMs = 10_000;

    /// <summary>
    /// Gets whether the crossfade setting is on.
    /// </summary>
    public bool IsEnabled =>
        string.Equals(_settings.GetSetting(SettingKeys.Crossfade, "false"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets whether a fade is in progress.
    /// </summary>
    public bool IsBusy => _active;

    /// <summary>
    /// Starts <paramref name="path"/>. When crossfade is off, the item starts at <paramref name="currentVolume"/>.
    /// </summary>
    /// <param name="path">The next item.</param>
    /// <param name="currentVolume">The volume before the change.</param>
    /// <param name="targetVolume">The volume to reach, and the volume restored by <see cref="Cancel"/>.</param>
    /// <returns>The play task.</returns>
    public async Task StartAsync(string path, int currentVolume, int targetVolume)
    {
        _target = targetVolume;
        _active = true;
        _fadedOut = false;
        _running = false;
        _beforePlay = null;
        _clock.Stop();
        await _playback.PlayAsync(path);
        if (!IsEnabled)
        {
            _playback.SetVolume(currentVolume);
            _active = false;
            return;
        }

        _steps = Ramp(currentVolume, targetVolume);
        _index = 0;
        _running = true;
        _clock.Start(ApplyStep);
        ApplyStep();
    }

    /// <summary>
    /// Starts <paramref name="path"/> at <paramref name="volume"/> when crossfade is off.
    /// When it is on, fades the outgoing item to silence first if <paramref name="fadeOut"/> is set, then fades the new item up.
    /// </summary>
    /// <param name="path">The next item.</param>
    /// <param name="volume">The operator volume. An in-progress fade keeps the volume it started from.</param>
    /// <param name="fadeOut">True when the current item is still playing, such as next, previous, or a library interrupt.</param>
    /// <param name="beforePlay">Runs on the operator thread immediately before the engine opens the next file. The audience uses it to keep the outgoing video frame.</param>
    /// <returns>The transition task.</returns>
    public async Task TransitionAsync(string path, int volume, bool fadeOut, Action? beforePlay = null)
    {
        var target = _active || _fadedOut ? _target : Math.Clamp(volume, 0, 100);
        var from = Math.Clamp(_playback.Volume, 0, 100);
        var generation = Begin(target);
        _beforePlay = beforePlay;
        if (!IsEnabled)
        {
            await PlayAsync(path, generation);
            if (generation != _generation)
                return;

            _playback.SetVolume(target);
            _active = false;
            return;
        }

        if (fadeOut && from > 0)
        {
            await RampAsync(Ramp(from, 0), generation);
            if (generation != _generation)
                return;
        }

        _playback.SetVolume(0);
        await PlayAsync(path, generation);
        if (generation != _generation)
            return;

        if (fadeOut)
            SkipOpeningSilence();

        if (_target > 0)
            await RampAsync(Ramp(0, _target), generation);

        if (generation == _generation)
        {
            _playback.SetVolume(_target);
            _active = false;
        }
    }

    /// <summary>
    /// Fades the current item to silence. Returns false when a newer fade or stop took over.
    /// </summary>
    /// <param name="operatorVolume">The slider volume to keep for a later fade-in.</param>
    /// <returns>True when the fade finished.</returns>
    public async Task<bool> FadeOutAsync(int operatorVolume)
    {
        if (!IsEnabled)
            return true;

        var from = Math.Clamp(_playback.Volume, 0, 100);
        var generation = Begin(Math.Clamp(operatorVolume, 0, 100));
        if (from <= 0)
        {
            if (generation == _generation)
            {
                _active = false;
                _fadedOut = true;
            }

            return generation == _generation;
        }

        await RampAsync(Ramp(from, 0), generation);
        if (generation != _generation)
            return false;

        _active = false;
        _fadedOut = true;
        return true;
    }

    /// <summary>
    /// Fades from silence up to <paramref name="operatorVolume"/>. Returns false when a newer fade took over.
    /// </summary>
    /// <param name="operatorVolume">The slider volume.</param>
    /// <returns>True when the fade finished.</returns>
    public async Task<bool> FadeInAsync(int operatorVolume)
    {
        if (!IsEnabled)
            return true;

        var generation = Begin(Math.Clamp(operatorVolume, 0, 100));
        if (_target <= 0)
        {
            _active = false;
            return true;
        }

        _playback.SetVolume(0);
        await RampAsync(Ramp(0, _target), generation);
        if (generation != _generation)
            return false;

        _playback.SetVolume(_target);
        _active = false;
        return true;
    }

    /// <summary>
    /// Points the rest of a running fade at <paramref name="volume"/>. A slider move during the fade uses this.
    /// </summary>
    /// <param name="volume">The operator volume, from 0 to 100.</param>
    public void Follow(int volume)
    {
        if (!_active && !_fadedOut)
            return;

        _target = Math.Clamp(volume, 0, 100);
        _fadedOut = false;
    }

    /// <summary>
    /// Stops the ramp and restores the target volume when a fade is running.
    /// </summary>
    public void Cancel()
    {
        var restore = _active || _fadedOut;
        var target = _target;
        Abort();
        if (restore)
            _playback.SetVolume(target);
    }

    /// <summary>
    /// Stops the ramp and leaves the engine volume where it is.
    /// </summary>
    public void Abort()
    {
        _active = false;
        _fadedOut = false;
        _generation++;
        _playCancel.Cancel();
        FinishRamp();
    }

    /// <summary>
    /// Builds the ordered volumes from <paramref name="from"/> toward <paramref name="to"/>.
    /// </summary>
    /// <param name="from">The starting volume.</param>
    /// <param name="to">The target volume.</param>
    /// <returns>The steps, including both ends. Equal volumes dip through zero.</returns>
    public static int[] Ramp(int from, int to)
    {
        if (from == to)
            return [from, 0, to];

        var steps = new List<int>();
        var direction = to > from ? 1 : -1;
        for (var value = from; value != to; value += direction * Math.Min(20, Math.Abs(to - value)))
            steps.Add(value);

        steps.Add(to);
        return steps.ToArray();
    }

    private int Begin(int target)
    {
        _target = target;
        _active = true;
        _fadedOut = false;
        _beforePlay = null;
        var generation = ++_generation;
        _playCancel.Cancel();
        _playCancel = new CancellationTokenSource();
        FinishRamp();
        return generation;
    }

    /// <summary>
    /// Reads how far crossfade seeks into the new item when Next replaces a playing track.
    /// A missing or unreadable value is <see cref="OpeningSkipMs"/>.
    /// </summary>
    /// <param name="settings">The store that holds <see cref="SettingKeys.CrossfadeForward"/>.</param>
    /// <returns>The skip in milliseconds, clamped to the playback-page range.</returns>
    public static long ReadForwardMs(ISettingsStore settings)
    {
        if (settings is null)
            throw new ArgumentNullException(nameof(settings));

        var fallback = OpeningSkipMs.ToString(CultureInfo.InvariantCulture);
        var text = settings.GetSetting(SettingKeys.CrossfadeForward, fallback);
        if (string.IsNullOrWhiteSpace(text)
            || !double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || double.IsNaN(number)
            || double.IsInfinity(number))
            return OpeningSkipMs;

        var rounded = (long)Math.Round(number);
        if (rounded < ForwardMinimumMs)
            return ForwardMinimumMs;
        if (rounded > ForwardMaximumMs)
            return ForwardMaximumMs;

        return rounded;
    }

    private void SkipOpeningSilence()
    {
        var skip = ReadForwardMs(_settings);
        if (skip <= 0)
            return;

        var duration = _playback.GetDuration();
        if (duration <= skip + 1_000)
            return;

        _playback.SetTime(skip);
    }

    private async Task PlayAsync(string path, int generation)
    {
        if (generation != _generation)
            return;

        var beforePlay = _beforePlay;
        _beforePlay = null;
        beforePlay?.Invoke();

        try
        {
            await _playback.PlayAsync(path, _playCancel.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private Task RampAsync(int[] steps, int generation)
    {
        if (generation != _generation)
            return Task.CompletedTask;

        _steps = steps;
        _index = 0;
        _running = true;
        var done = new TaskCompletionSource();
        _rampDone = done;
        _clock.Start(ApplyStep);
        ApplyStep();
        return done.Task;
    }

    private void FinishRamp()
    {
        var done = _rampDone;
        _rampDone = null;
        _running = false;
        _clock.Stop();
        done?.TrySetResult();
    }

    private void ApplyStep()
    {
        if (!_running || _index >= _steps.Length)
        {
            FinishRamp();
            return;
        }

        _playback.SetVolume(_steps[_index]);
        _index++;
    }
}
