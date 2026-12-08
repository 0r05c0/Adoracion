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
/// Checks the Windows Media Foundation adapter against the sample clip.
/// </summary>
public class MediaFoundationPlaybackTests
{
    /// <summary>
    /// WebM, FLV, and MKV are outside the Media Foundation list.
    /// </summary>
    [Fact]
    public void Supported_extensions_exclude_webm_flv_and_mkv()
    {
        Assert.Contains(".mp4", MediaFoundationPlayback.SupportedExtensions);
        Assert.Contains(".mp3", MediaFoundationPlayback.SupportedExtensions);
        Assert.DoesNotContain(".webm", MediaFoundationPlayback.SupportedExtensions);
        Assert.DoesNotContain(".flv", MediaFoundationPlayback.SupportedExtensions);
        Assert.DoesNotContain(".mkv", MediaFoundationPlayback.SupportedExtensions);
    }

    /// <summary>
    /// The aperture blob is the picture size. The coded frame is taller, and that extra part is padding.
    /// </summary>
    [Fact]
    public void A_display_aperture_is_the_picture_inside_the_padded_frame()
    {
        var blob = new byte[16];
        BitConverter.GetBytes(1920).CopyTo(blob, 8);
        BitConverter.GetBytes(1080).CopyTo(blob, 12);

        var aperture = MediaFoundationPlayback.ApertureSize(blob);

        Assert.Equal((1920, 1080), aperture);
        Assert.Equal((1920, 1080), VideoPadding.Visible(1920, 1088, aperture.Width, aperture.Height));
        Assert.Equal((0, 0), MediaFoundationPlayback.ApertureSize(null));
        Assert.Equal((0, 0), MediaFoundationPlayback.ApertureSize([]));
    }

    /// <summary>
    /// The sample clip plays, pauses, seeks, reports duration, delivers one frame, and ends.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Sample_clip_plays_on_windows()
    {
        var clip = Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4");
        Assert.True(File.Exists(clip), clip);

        using var playback = new MediaFoundationPlayback();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(clip);
        var deliveredFrame = WaitFor(TimeSpan.FromSeconds(10), () => frame);
        Assert.NotNull(deliveredFrame);
        Assert.Equal(64, deliveredFrame.Width);
        Assert.Equal(64, deliveredFrame.Height);
        Assert.True(deliveredFrame.Stride >= 64 * 4);
        Assert.True(deliveredFrame.Bgra.Length >= deliveredFrame.Stride * deliveredFrame.Height);
        Assert.True(playback.GetDuration() >= 900);

        playback.TogglePlayPause();
        Assert.False(playback.IsPlaying);
        playback.SetTime(400);
        Assert.Equal(400, playback.GetTime());

        playback.TogglePlayPause();
        Assert.True(WaitUntil(TimeSpan.FromSeconds(10), () => playback.ReachedEnd));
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

        throw new TimeoutException("The Media Foundation adapter did not reach the expected state.");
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
