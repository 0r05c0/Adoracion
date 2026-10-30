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

using System.Threading.Tasks;
using Adoracion.Core.Interfaces;
using Adoracion.Infrastructure.Services;
using Moq;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks playback commands before a media engine is started.
/// </summary>
public class PlaybackServiceTests
{
    /// <summary>
    /// A new service is not playing and does not start an engine in the constructor.
    /// </summary>
    [Fact]
    public void Is_not_playing_before_the_engine_starts()
    {
        using var playback = CreatePlayback();

        Assert.False(playback.IsPlaying);
        Assert.Equal(0, playback.GetTime());
        Assert.Equal(0, playback.GetDuration());
    }

    /// <summary>
    /// Transport commands return without throwing when no engine has been created.
    /// </summary>
    [Fact]
    public async Task Transport_commands_do_not_throw_before_the_engine_starts()
    {
        using var playback = CreatePlayback();

        await playback.PlayAsync("hymn.mp3");
        playback.TogglePlayPause();
        playback.Stop();
        playback.SetVolume(50);
        playback.SetTime(10);

        Assert.False(playback.IsPlaying);
    }

    private static PlaybackService CreatePlayback()
    {
        var logger = new Mock<ILoggingService>();
        return new PlaybackService(logger.Object);
    }
}
