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

using System.Diagnostics;
using Adoracion.Core.Media;
using Adoracion.Infrastructure.Engines;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Checks the Linux GStreamer adapter. The clip test runs on the Ubuntu runner.
/// </summary>
public class GStreamerPlaybackTests
{
    /// <summary>
    /// A missing plugin message stays visible, and an empty failure is not silent.
    /// </summary>
    [Fact]
    public void A_missing_plugin_is_an_error()
    {
        Assert.Equal(
            "Your GStreamer installation is missing a plug-in.",
            GStreamerPlayback.DescribeFailure("Your GStreamer installation is missing a plug-in."));
        Assert.False(string.IsNullOrWhiteSpace(GStreamerPlayback.DescribeFailure(null)));
        Assert.False(string.IsNullOrWhiteSpace(GStreamerPlayback.DescribeFailure("  ")));
    }

    /// <summary>
    /// Opening the adapter off Linux fails immediately.
    /// </summary>
    [Fact]
    public async Task Playback_off_linux_does_not_hang()
    {
        if (OperatingSystem.IsLinux())
            return;

        using var playback = new GStreamerPlayback();
        var watch = Stopwatch.StartNew();
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => playback.PlayAsync("clip.mp4"));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// The sample clip plays, pauses, seeks, reports duration, delivers one frame, and ends.
    /// </summary>
#if LINUX
    [Fact]
#else
    [Fact(Skip = "GStreamer runs on Linux.")]
#endif
    public async Task Sample_clip_plays_on_linux()
    {
        var clip = Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4");
        Assert.True(File.Exists(clip), clip);

        using var playback = new GStreamerPlayback();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(clip);
        var deliveredFrame = WaitFor(TimeSpan.FromSeconds(15), () => frame);
        Assert.NotNull(deliveredFrame);
        Assert.Equal(64, deliveredFrame.Width);
        Assert.Equal(64, deliveredFrame.Height);
        Assert.True(playback.GetDuration() >= 900);

        playback.TogglePlayPause();
        Assert.False(playback.IsPlaying);
        playback.SetTime(400);
        Assert.Equal(400, playback.GetTime());

        playback.TogglePlayPause();
        Assert.True(WaitUntil(TimeSpan.FromSeconds(15), () => playback.ReachedEnd));
        Assert.False(playback.IsPlaying);
        Assert.Null(playback.Error);
    }

    private static T WaitFor<T>(TimeSpan timeout, Func<T?> ready)
        where T : class
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            var value = ready();
            if (value is not null)
                return value;

            Thread.Sleep(20);
        }

        throw new TimeoutException("The GStreamer adapter did not reach the expected state.");
    }

    private static bool WaitUntil(TimeSpan timeout, Func<bool> ready)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (ready())
                return true;

            Thread.Sleep(20);
        }

        return false;
    }
}
