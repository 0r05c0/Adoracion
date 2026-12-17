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
/// Level math from a buffer. No sound device is opened.
/// </summary>
public class AudioMeterTests
{
    /// <summary>
    /// Silence stays at zero, and a tone raises the band that contains it.
    /// </summary>
    [Fact]
    public void Silence_stays_zero_and_a_tone_raises_a_band()
    {
        var silent = AudioMeter.Measure(new float[2048], 1, 8000);
        Assert.Equal(AudioMeter.BandCount, silent.Length);
        Assert.All(silent, level => Assert.Equal(0, level));

        var tone = new float[2048];
        for (var index = 0; index < tone.Length; index++)
            tone[index] = (float)Math.Sin(2 * Math.PI * 440 * index / 8000);

        var levels = AudioMeter.Measure(tone, 1, 8000);
        var loudest = 0d;
        var loudestIndex = 0;
        for (var index = 0; index < levels.Length; index++)
        {
            if (levels[index] > loudest)
            {
                loudest = levels[index];
                loudestIndex = index;
            }
        }

        Assert.True(loudest > 0.4);
        Assert.True(loudestIndex > 0);
    }

    /// <summary>
    /// The speaker copy keeps the samples. Mute scales them to zero instead of dropping the callback's output.
    /// </summary>
    [Fact]
    public void Speaker_copy_keeps_full_volume_and_mutes_to_zero()
    {
        float[] samples = [0.5f, -0.25f];
        Assert.Equal(samples, AudioMeter.ScaleForSpeakers(samples, 100));

        var muted = AudioMeter.ScaleForSpeakers(samples, 0);
        Assert.Equal(samples.Length, muted.Length);
        Assert.All(muted, sample => Assert.Equal(0, sample));
    }

    /// <summary>
    /// Signed 16-bit PCM stays at full level. That is the layout LibVLC's memory output delivers to the speakers.
    /// </summary>
    [Fact]
    public void Signed_16_bit_pcm_stays_loud_enough_to_hear()
    {
        var pcm = new short[2048];
        for (var index = 0; index < pcm.Length; index++)
            pcm[index] = (short)(Math.Sin(2 * Math.PI * 440 * index / 8000) * short.MaxValue);

        var floats = AudioMeter.FromSigned16(pcm);
        Assert.True(Math.Abs(floats.Max()) > 0.9f);
        Assert.Equal(pcm, AudioMeter.ToSigned16(floats));

        var levels = AudioMeter.Measure(floats, 1, 8000);
        Assert.Contains(levels, level => level > 0.4);

        var muted = AudioMeter.ToSigned16(AudioMeter.ScaleForSpeakers(floats, 0));
        Assert.All(muted, sample => Assert.Equal((short)0, sample));
    }

    /// <summary>
    /// Speaker volume scales the 16-bit block in place. Full volume keeps every sample.
    /// </summary>
    [Fact]
    public void Volume_scales_signed_samples_in_place()
    {
        short[] full = [1000, -2000];
        AudioMeter.ApplyVolume(full, 100);
        Assert.Equal([(short)1000, (short)-2000], full);

        short[] half = [10000, -10000];
        AudioMeter.ApplyVolume(half, 50);
        Assert.Equal([(short)5000, (short)-5000], half);

        short[] silent = [1000, -2000];
        AudioMeter.ApplyVolume(silent, 0);
        Assert.Equal([(short)0, (short)0], silent);
    }
}
