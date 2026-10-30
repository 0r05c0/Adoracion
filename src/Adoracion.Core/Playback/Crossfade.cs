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
    private int[] _steps = [];
    private int _index;
    private int _target;
    private bool _running;

    /// <summary>
    /// Creates the fade.
    /// </summary>
    /// <param name="playback">The playback port.</param>
    /// <param name="settings">The store that holds the crossfade switch.</param>
    /// <param name="clock">Advances one volume step per tick.</param>
    public Crossfade(IPlaybackService playback, ISettingsStore settings, IPlaybackClock clock)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>
    /// Gets whether the crossfade setting is on.
    /// </summary>
    public bool IsEnabled =>
        string.Equals(_settings.GetSetting(SettingKeys.Crossfade, "false"), "true", StringComparison.OrdinalIgnoreCase);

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
        _running = false;
        _clock.Stop();
        await _playback.PlayAsync(path);
        if (!IsEnabled)
        {
            _playback.SetVolume(currentVolume);
            return;
        }

        _steps = Ramp(currentVolume, targetVolume);
        _index = 0;
        _running = true;
        _clock.Start(ApplyStep);
        ApplyStep();
    }

    /// <summary>
    /// Stops the ramp and sets the target volume.
    /// </summary>
    public void Cancel()
    {
        _running = false;
        _clock.Stop();
        _playback.SetVolume(_target);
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

    private void ApplyStep()
    {
        if (!_running || _index >= _steps.Length)
        {
            _running = false;
            _clock.Stop();
            return;
        }

        _playback.SetVolume(_steps[_index]);
        _index++;
    }
}
