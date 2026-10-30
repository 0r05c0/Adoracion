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
using Adoracion.Infrastructure.Services;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Plays the sample clip through LibVLC callbacks when the LGPL libraries are beside the test.
/// </summary>
public class LibVlcPlaybackTests
{
    /// <summary>
    /// The clip test runs only when a libvlc folder is present.
    /// </summary>
    [Fact]
    public async Task Sample_clip_plays_when_libvlc_is_available()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "libvlc");
        if (!Directory.Exists(folder))
            return;

        var clip = Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4");
        var logger = new NoLog();
        using var playback = new PlaybackService(logger);
        playback.InitializeCore();
        playback.CreateMediaPlayer();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(clip);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (frame is null && watch.Elapsed < TimeSpan.FromSeconds(15))
            Thread.Sleep(20);

        Assert.NotNull(frame);
        Assert.True(playback.GetDuration() > 0);
        playback.Stop();
    }

    private sealed class NoLog : ILoggingService
    {
        public void Log(string message)
        {
        }
    }
}
