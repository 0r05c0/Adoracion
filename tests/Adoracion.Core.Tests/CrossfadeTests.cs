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

using Adoracion.Core.Playback;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the crossfade ramp without an engine.
/// </summary>
public class CrossfadeTests
{
    /// <summary>
    /// Crossfade off starts the next item at the current volume.
    /// </summary>
    [Fact]
    public async Task Disabled_starts_at_the_current_volume()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var fade = new Crossfade(playback, new FakeSettingsStore(), clock);

        await fade.StartAsync("next.mp3", 70, 90);

        Assert.Contains("play:next.mp3", playback.Calls);
        Assert.Equal(70, playback.Volume);
        Assert.False(clock.IsRunning);
        clock.Tick();
        Assert.Equal(70, playback.Volume);
    }

    /// <summary>
    /// Crossfade on moves from the current volume toward the target in order.
    /// </summary>
    [Fact]
    public async Task Enabled_ramps_in_order()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        await fade.StartAsync("next.mp3", 40, 80);

        var volumes = playback.Calls.Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToList();
        clock.Tick();
        clock.Tick();
        volumes = playback.Calls.Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToList();
        var numbers = volumes.Select(call => int.Parse(call["volume:".Length..])).ToArray();
        Assert.Equal(new[] { 40, 60, 80 }, numbers);
        Assert.Equal(80, numbers[^1]);
    }

    /// <summary>
    /// Cancelling a ramp restores the target volume and ignores later ticks.
    /// </summary>
    [Fact]
    public async Task Cancel_restores_the_target_volume()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        await fade.StartAsync("next.mp3", 80, 80);
        fade.Cancel();
        clock.Tick();

        Assert.Equal(80, playback.Volume);
        Assert.Equal("volume:80", playback.Calls.Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
    }
}
