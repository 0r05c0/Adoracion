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
using Adoracion.Infrastructure.Engines;
using Adoracion.Infrastructure.Services;

namespace Adoracion.IntegrationTests;

/// <summary>
    /// Plays the sample clip through LibVLC callbacks when LibVLC is installed.
/// </summary>
public class LibVlcPlaybackTests
{
    /// <summary>
    /// The clip test runs when the system library or a libvlc folder is present.
    /// </summary>
    [Fact]
    public async Task Sample_clip_plays_when_libvlc_is_available()
    {
        if (!LibVlcPresent())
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
        Assert.Equal(64, frame.Width);
        Assert.Equal(64, frame.Height);
        Assert.True(playback.GetDuration() > 0);
        playback.Stop();
    }

    /// <summary>
    /// A full HD clip arrives 1080 lines tall. Decoder padding below the picture is dropped.
    /// </summary>
    [Fact]
    public async Task Full_hd_frame_has_no_padding_line()
    {
        if (!LibVlcPresent())
            return;

        var logger = new NoLog();
        using var playback = new PlaybackService(logger);
        playback.InitializeCore();
        playback.CreateMediaPlayer();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(Path.Combine(AppContext.BaseDirectory, "media", "hd.mp4"));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (frame is null && watch.Elapsed < TimeSpan.FromSeconds(15))
            Thread.Sleep(20);

        VideoFrameAssert.IsRedPicture(frame);
        playback.Stop();
    }

    /// <summary>
    /// The memory audio output is signed 16-bit PCM, and the speaker devices use that same layout.
    /// </summary>
    [Fact]
    public void Memory_output_uses_signed_16_bit_pcm()
    {
        Assert.Equal("S16N", PlaybackService.AudioFormat);
        Assert.Equal(44100u, PlaybackService.AudioRate);
        Assert.Equal(2u, PlaybackService.AudioChannels);
        Assert.Equal(1, PcmSpeaker.PcmFormatTag);
        Assert.Equal(3, PcmSpeaker.PulseSigned16Le);
        Assert.True(PcmSpeaker.WaveHeaderMatchesDriver());
        Assert.Equal(200, PcmSpeaker.TargetLatencyMs);
        Assert.Equal(44100 * 2 * 2 * 200 / 1000, PcmSpeaker.LatencyBytes(44100, 2, 200));
        Assert.True(PcmSpeaker.FitsLatency(0, 0, 80_000, 1000));
        Assert.True(PcmSpeaker.FitsLatency(80_000, 1, 80_000, 1000));
        Assert.False(PcmSpeaker.FitsLatency(20_000, 2, 8_000, 20_000));
    }

    private static bool LibVlcPresent() =>
        new InstalledEngineAvailability(AppContext.BaseDirectory).IsLibVlcAvailable;

    private sealed class NoLog : ILoggingService
    {
        public void Log(string message)
        {
        }
    }
}
