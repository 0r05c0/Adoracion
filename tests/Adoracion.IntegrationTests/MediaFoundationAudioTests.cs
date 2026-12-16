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

using Adoracion.Core.Media;
using Adoracion.Infrastructure.Engines;
using SharpGen.Runtime;
using Vortice.MediaFoundation;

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

    /// <summary>
    /// A full HD clip arrives 1080 lines tall, and its last line is picture, not the decoder's green padding.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Full_hd_frame_has_no_padding_line()
    {
        using var playback = new MediaFoundationPlayback();
        VideoFrame? frame = null;
        playback.FrameReady += (_, delivered) => frame ??= delivered;

        await playback.PlayAsync(Path.Combine(AppContext.BaseDirectory, "media", "hd.mp4"));
        await WaitFor(() => frame is not null);
        VideoFrameAssert.IsRedPicture(frame);
        playback.Stop();
    }

    /// <summary>
    /// After a pause the session starts again from where it stopped, twice in a row, with no audio device involved.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Resume_after_pause_delivers_audio_again()
    {
        var path = Path.Combine(Path.GetTempPath(), "adoracion-tone-" + Guid.NewGuid().ToString("N") + ".wav");
        WriteTone(path, seconds: 20);
        try
        {
            using var sink = new CountingSink();
            using var audio = MediaFoundationAudio.TryOpen(path, sink.CreateRenderer, out var error);
            Assert.True(audio is not null, error);
            audio.Start(0);

            await WaitFor(() => sink.Bytes > 4000);
            Assert.True(sink.Bytes > 4000, "no audio reached the renderer");

            for (var round = 1; round <= 2; round++)
            {
                audio.Pause();
                await WaitFor(() => { audio.Update(); return audio.Paused; });
                await Task.Delay(300);
                var heldBytes = sink.Bytes;
                var heldPosition = audio.PositionMs;
                await Task.Delay(400);
                Assert.True(audio.Paused, "round " + round + ": the session did not report the pause");
                Assert.Equal(heldBytes, sink.Bytes);
                Assert.Equal(heldPosition, audio.PositionMs);

                audio.Resume();
                await WaitFor(() => sink.Bytes > heldBytes + 4000);
                Assert.True(sink.Bytes > heldBytes + 4000, "round " + round + ": no audio after resume");
                Assert.True(audio.PositionMs > heldPosition, "round " + round + ": the clock did not continue");
                Assert.Null(audio.Error);
                Assert.True(audio.Running);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Levels keep arriving after the preroll. A rateless tap receives about one second and then the bars freeze until the next item.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public async Task Meter_keeps_reporting_after_the_preroll()
    {
        var path = Path.Combine(Path.GetTempPath(), "adoracion-tone-" + Guid.NewGuid().ToString("N") + ".wav");
        WriteTone(path, seconds: 5);
        try
        {
            using var sink = new CountingSink();
            using var audio = MediaFoundationAudio.TryOpen(path, sink.CreateRenderer, out var error);
            Assert.True(audio is not null, error);

            var count = 0;
            var latest = 0L;
            var loudLate = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            audio.LevelsMeasured += levels =>
            {
                if (levels.Length == 0)
                    return;

                var at = watch.ElapsedMilliseconds;
                Interlocked.Increment(ref count);
                Interlocked.Exchange(ref latest, at);
                if (at < 1500)
                    return;

                foreach (var level in levels)
                {
                    if (level > 0.05)
                    {
                        Interlocked.Exchange(ref loudLate, 1);
                        break;
                    }
                }
            };

            audio.Start(0);
            await WaitFor(() =>
            {
                audio.Update();
                return audio.PositionMs > 1800 || audio.Ended || audio.Error is not null;
            });

            Assert.Null(audio.Error);
            Assert.False(audio.Ended);
            Assert.True(audio.PositionMs > 1800, "the playhead stopped during the preroll");
            Assert.True(Volatile.Read(ref count) >= 4, "the meter published " + count + " blocks");
            Assert.True(Volatile.Read(ref latest) > 1500, "levels stopped at " + latest + " ms");
            Assert.Equal(1, Volatile.Read(ref loudLate));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A renderer that cannot be created gives a reason instead of silence.
    /// </summary>
#if WINDOWS
    [Fact]
#else
    [Fact(Skip = "Media Foundation runs on Windows.")]
#endif
    public void A_renderer_that_cannot_be_created_reports_why()
    {
        var path = Path.Combine(Path.GetTempPath(), "adoracion-tone-" + Guid.NewGuid().ToString("N") + ".wav");
        WriteTone(path, seconds: 1);
        try
        {
            var audio = MediaFoundationAudio.TryOpen(
                path,
                () => throw new InvalidOperationException("no audio device"),
                out var error);

            Assert.Null(audio);
            Assert.Equal("no audio device", error);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class CountingSink : CallbackBase, IMFSampleGrabberSinkCallback
    {
        private long _bytes;

        public long Bytes => Interlocked.Read(ref _bytes);

        public IMFActivate CreateRenderer()
        {
            using var type = MediaFactory.MFCreateMediaType();
            type.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Audio);
            type.Set(MediaTypeAttributeKeys.Subtype, AudioFormatGuids.Pcm);
            type.Set(MediaTypeAttributeKeys.AudioNumChannels, 1u);
            type.Set(MediaTypeAttributeKeys.AudioSamplesPerSecond, 44100u);
            type.Set(MediaTypeAttributeKeys.AudioBitsPerSample, 16u);
            type.Set(MediaTypeAttributeKeys.AudioBlockAlignment, 2u);
            type.Set(MediaTypeAttributeKeys.AudioAvgBytesPerSecond, 88200u);
            return MediaFactory.MFCreateSampleGrabberSinkActivate(type, this);
        }

        public void OnClockStart(long systemTime, long clockStartOffset)
        {
        }

        public void OnClockStop(long systemTime)
        {
        }

        public void OnClockPause(long systemTime)
        {
        }

        public void OnClockRestart(long systemTime)
        {
        }

        public void OnClockSetRate(long systemTime, float playbackRate)
        {
        }

        public void OnSetPresentationClock(IMFPresentationClock presentationClock)
        {
        }

        public void OnProcessSample(Guid majorMediaType, int sampleFlags, long sampleTime, long sampleDuration, Span<byte> sampleBuffer) =>
            Interlocked.Add(ref _bytes, sampleBuffer.Length);

        public void OnShutdown()
        {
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
