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

using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Checks that the playback fake records transport calls.
/// </summary>
public class FakePlaybackServiceTests
{
    /// <summary>
    /// Play, pause, stop, volume, and seek are stored without an engine.
    /// </summary>
    [Fact]
    public async Task Records_play_pause_stop_volume_and_seek()
    {
        using var playback = new FakePlaybackService { Duration = 9_000 };

        await playback.PlayAsync("hymn.mp3");
        playback.TogglePlayPause();
        playback.Stop();
        playback.SetVolume(40);
        playback.SetTime(1_500);

        Assert.Equal(
            new[] { "play:hymn.mp3", "pause", "stop", "volume:40", "seek:1500" },
            playback.Calls);
        Assert.False(playback.IsPlaying);
        Assert.Equal(40, playback.Volume);
        Assert.Equal(1_500, playback.GetTime());
        Assert.Equal(9_000, playback.GetDuration());
    }
}
