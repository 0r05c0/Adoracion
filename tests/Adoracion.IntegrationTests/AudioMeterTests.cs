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
}
