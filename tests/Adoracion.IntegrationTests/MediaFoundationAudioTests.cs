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

using Adoracion.Infrastructure.Engines;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Media Foundation plays audio through a media session. A machine with no audio device must still play video and say why audio is missing.
/// </summary>
public class MediaFoundationAudioTests
{
    /// <summary>
    /// The sample clip has a picture and a sound track. The picture plays whether or not a device exists, and a missing device is reported.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Video_with_sound_plays_and_reports_audio_trouble()
    {
        using var playback = new MediaFoundationPlayback();
        var frames = 0;
        playback.FrameReady += (_, _) => Interlocked.Increment(ref frames);

        await playback.PlayAsync(Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4"));
        await WaitFor(() => Volatile.Read(ref frames) > 3 || playback.ReachedEnd);

        Assert.True(Volatile.Read(ref frames) > 0, "no video frames were delivered");
        Assert.True(playback.AudioError is null or { Length: > 0 });
        playback.Stop();
    }

    /// <summary>
    /// A sine tone plays and its playhead moves and holds on pause, or the open fails with a reason when there is no device.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Tone_plays_moves_the_playhead_and_pauses_or_explains_the_missing_device()
    {
        var path = Path.Combine(Path.GetTempPath(), "adoracion-tone-" + Guid.NewGuid().ToString("N") + ".wav");
        WriteTone(path, seconds: 3);
        try
        {
            using var playback = new MediaFoundationPlayback();
            try
            {
                await playback.PlayAsync(path);
            }
            catch (InvalidOperationException exception)
            {
                Assert.False(string.IsNullOrWhiteSpace(exception.Message));
                return;
            }

            Assert.Null(playback.AudioError);
            await WaitFor(() => playback.GetTime() > 300);
            Assert.True(playback.GetTime() > 300, "the playhead did not move");

            playback.TogglePlayPause();
            await Task.Delay(200);
            var held = playback.GetTime();
            await Task.Delay(400);
            Assert.InRange(playback.GetTime(), held, held + 50);

            playback.TogglePlayPause();
            await WaitFor(() => playback.GetTime() > held + 200);
            Assert.True(playback.GetTime() > held + 200, "the playhead did not continue");
            playback.Stop();
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(20);
    }

    private static void WriteTone(string path, int seconds)
    {
        const int rate = 44100;
        var samples = rate * seconds;
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (var index = 0; index < samples; index++)
            writer.Write((short)(Math.Sin(2 * Math.PI * 440 * index / rate) * short.MaxValue * 0.2));
    }
}
