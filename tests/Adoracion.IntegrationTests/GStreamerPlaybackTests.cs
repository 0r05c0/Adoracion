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
    /// The playbin keeps the desktop sink, scales the volume, and tees a level branch. No pipeline is built.
    /// </summary>
    [Fact]
    public void Launch_description_includes_the_audio_sink_and_volume()
    {
        var description = GStreamerPlayback.LaunchDescription("file:///tmp/hymn.mp3", 80);
        Assert.Contains("autoaudiosink", description, StringComparison.Ordinal);
        Assert.Contains("name=level", description, StringComparison.Ordinal);
        Assert.Contains("leaky=downstream", description, StringComparison.Ordinal);
        Assert.Contains("volume=0.80", description, StringComparison.Ordinal);
        Assert.Contains("videosink", description, StringComparison.Ordinal);
    }

    /// <summary>
    /// Audio keeps playing when no picture arrives, and a stuck playhead is still a failure.
    /// </summary>
    [Fact]
    public void A_moving_playhead_without_a_picture_is_not_a_stall()
    {
        Assert.False(GStreamerPlayback.PictureStallIsFatal(gotFrame: false, positionMs: 500, TimeSpan.FromSeconds(9)));
        Assert.False(GStreamerPlayback.PictureStallIsFatal(gotFrame: false, positionMs: 0, TimeSpan.FromSeconds(3)));
        Assert.True(GStreamerPlayback.PictureStallIsFatal(gotFrame: false, positionMs: 0, TimeSpan.FromSeconds(8)));
        Assert.False(GStreamerPlayback.PictureStallIsFatal(gotFrame: true, positionMs: 0, TimeSpan.FromSeconds(9)));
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
        Assert.True(WaitUntil(TimeSpan.FromSeconds(15), () => frame is not null || playback.Error is not null));
        Assert.Null(playback.Error);
        var deliveredFrame = frame;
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

    /// <summary>
    /// A full HD clip arrives 1080 lines tall, and its last line is picture, not padding.
    /// </summary>
#if LINUX
    [Fact]
#else
    [Fact(Skip = "GStreamer runs on Linux.")]
#endif
    public async Task Full_hd_frame_has_no_padding_line()
    {
        using var playback = new GStreamerPlayback();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(Path.Combine(AppContext.BaseDirectory, "media", "hd.mp4"));
        Assert.True(WaitUntil(TimeSpan.FromSeconds(15), () => frame is not null || playback.Error is not null));
        Assert.Null(playback.Error);
        VideoFrameAssert.IsRedPicture(frame);
        playback.Stop();
    }

    /// <summary>
    /// An audio file plays through to the end and the playhead moves without a video frame.
    /// </summary>
#if LINUX
    [Fact]
#else
    [Fact(Skip = "GStreamer runs on Linux.")]
#endif
    public async Task Audio_file_plays_without_a_picture()
    {
        var path = Path.Combine(Path.GetTempPath(), "adoracion-tone-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            WriteTone(path, seconds: 2);
            using var playback = new GStreamerPlayback();
            playback.SetVolume(80);
            await playback.PlayAsync(path);
            Assert.True(WaitUntil(TimeSpan.FromSeconds(8), () => playback.GetTime() > 200 || playback.Error is not null));
            Assert.Null(playback.Error);
            Assert.True(playback.GetTime() > 200);
            Assert.True(WaitUntil(TimeSpan.FromSeconds(8), () => playback.ReachedEnd));
            Assert.Null(playback.Error);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static void WriteTone(string path, int seconds)
    {
        const int rate = 8000;
        var samples = rate * seconds;
        var dataBytes = samples * 2;
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(dataBytes);
        for (var index = 0; index < samples; index++)
        {
            var sample = (short)(Math.Sin(2 * Math.PI * 440 * index / rate) * 8000);
            writer.Write(sample);
        }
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
