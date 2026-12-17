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

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Turns a block of PCM into visualizer levels. Engines call it. Tests call it with a buffer and do not open a sound device.
/// </summary>
internal static class AudioMeter
{
    /// <summary>Gets how many levels a block produces.</summary>
    public const int BandCount = 15;

    /// <summary>
    /// Measures <paramref name="interleaved"/> as levels from 0 to 1. Silence is all zeros.
    /// </summary>
    /// <param name="interleaved">Samples for every channel, one frame after another.</param>
    /// <param name="channels">The channel count. A stereo block uses 2.</param>
    /// <param name="sampleRate">The sample rate in hertz.</param>
    /// <returns>One level per band.</returns>
    public static double[] Measure(ReadOnlySpan<float> interleaved, int channels, int sampleRate)
    {
        var levels = new double[BandCount];
        if (channels < 1 || sampleRate < 1000 || interleaved.Length < channels * 64)
            return levels;

        var frames = Math.Min(interleaved.Length / channels, 4096);
        var mono = new float[frames];
        double energy = 0;
        for (var frame = 0; frame < frames; frame++)
        {
            float sum = 0;
            var start = frame * channels;
            for (var channel = 0; channel < channels; channel++)
                sum += interleaved[start + channel];

            var sample = sum / channels;
            mono[frame] = sample;
            energy += sample * sample;
        }

        if (energy / frames < 1e-8)
            return levels;

        var count = LargestPowerOfTwo(frames);
        var real = new double[count];
        var imag = new double[count];
        Spectrum(mono, count, real, imag);

        var high = sampleRate * 0.45;
        const double low = 40d;
        var nyquist = count / 2;
        for (var band = 0; band < BandCount; band++)
        {
            var startFrequency = low * Math.Pow(high / low, Math.Max(0, band - 0.5) / (BandCount - 1));
            var endFrequency = low * Math.Pow(high / low, Math.Min(BandCount - 1, band + 0.5) / (BandCount - 1));
            var startBin = Math.Max(1, (int)(startFrequency * count / sampleRate));
            var endBin = Math.Min(nyquist, (int)Math.Ceiling(endFrequency * count / sampleRate));
            if (endBin <= startBin)
                endBin = Math.Min(nyquist, startBin + 1);

            var peak = 0d;
            for (var bin = startBin; bin < endBin; bin++)
            {
                var magnitude = Math.Sqrt(real[bin] * real[bin] + imag[bin] * imag[bin]) / (count / 2d);
                if (magnitude > peak)
                    peak = magnitude;
            }

            levels[band] = LevelFromMagnitude(peak);
        }

        return levels;
    }

    /// <summary>
    /// Copies <paramref name="samples"/> at <paramref name="volume"/> so a listener can still play them.
    /// A callback that only keeps the copy for the meter would drop the sound.
    /// </summary>
    /// <param name="samples">The PCM the callback received.</param>
    /// <param name="volume">The playback volume from 0 to 100.</param>
    /// <returns>The samples to write to the speakers.</returns>
    public static float[] ScaleForSpeakers(ReadOnlySpan<float> samples, int volume)
    {
        var gain = Math.Clamp(volume, 0, 100) / 100f;
        var scaled = new float[samples.Length];
        for (var index = 0; index < samples.Length; index++)
            scaled[index] = samples[index] * gain;

        return scaled;
    }

    /// <summary>
    /// Scales <paramref name="samples"/> in place for the speaker volume. Full volume leaves the block unchanged.
    /// </summary>
    /// <param name="samples">Signed 16-bit PCM about to be written.</param>
    /// <param name="volume">The playback volume from 0 to 100.</param>
    public static void ApplyVolume(Span<short> samples, int volume)
    {
        if (samples.IsEmpty || volume >= 100)
            return;

        if (volume <= 0)
        {
            samples.Clear();
            return;
        }

        var gain = volume / 100f;
        for (var index = 0; index < samples.Length; index++)
        {
            var value = Math.Clamp(samples[index] * gain, short.MinValue, short.MaxValue);
            samples[index] = (short)MathF.Round(value);
        }
    }

    /// <summary>
    /// Turns signed 16-bit PCM into float samples from -1 to 1. LibVLC's memory output delivers this integer layout.
    /// </summary>
    /// <param name="samples">Interleaved native-endian shorts from the audio callback.</param>
    /// <returns>One float per short.</returns>
    public static float[] FromSigned16(ReadOnlySpan<short> samples)
    {
        var floats = new float[samples.Length];
        for (var index = 0; index < samples.Length; index++)
            floats[index] = samples[index] / 32768f;

        return floats;
    }

    /// <summary>
    /// Turns float samples back into signed 16-bit PCM for the speakers.
    /// </summary>
    /// <param name="samples">Floats from -1 to 1, already scaled for the volume.</param>
    /// <returns>Clamped native-endian shorts.</returns>
    public static short[] ToSigned16(ReadOnlySpan<float> samples)
    {
        var pcm = new short[samples.Length];
        for (var index = 0; index < samples.Length; index++)
        {
            var value = Math.Clamp(samples[index] * 32768f, short.MinValue, short.MaxValue);
            pcm[index] = (short)MathF.Round(value);
        }

        return pcm;
    }

    private static double LevelFromMagnitude(double magnitude)
    {
        if (magnitude < 1e-6)
            return 0;

        // Full scale is 0 dB. A band quieter than -60 dB stays at zero.
        var decibels = 20 * Math.Log10(magnitude);
        var level = (decibels + 60) / 60d;
        if (level < 0)
            return 0;
        if (level > 1)
            return 1;

        return level;
    }

    private static int LargestPowerOfTwo(int value)
    {
        var count = 1;
        while (count * 2 <= value)
            count *= 2;

        return count;
    }

    private static void Spectrum(float[] mono, int count, double[] real, double[] imag)
    {
        var bits = 0;
        for (var size = count; size > 1; size >>= 1)
            bits++;

        for (var index = 0; index < count; index++)
        {
            var reversed = 0;
            var value = index;
            for (var bit = 0; bit < bits; bit++)
            {
                reversed = (reversed << 1) | (value & 1);
                value >>= 1;
            }

            var window = 0.5 - 0.5 * Math.Cos(2 * Math.PI * index / count);
            real[reversed] = mono[index] * window;
            imag[reversed] = 0;
        }

        for (var size = 2; size <= count; size <<= 1)
        {
            var half = size / 2;
            var step = -2 * Math.PI / size;
            for (var start = 0; start < count; start += size)
            {
                for (var bin = 0; bin < half; bin++)
                {
                    var angle = step * bin;
                    var turnReal = Math.Cos(angle);
                    var turnImag = Math.Sin(angle);
                    var even = start + bin;
                    var odd = even + half;
                    var mixedReal = turnReal * real[odd] - turnImag * imag[odd];
                    var mixedImag = turnReal * imag[odd] + turnImag * real[odd];
                    real[odd] = real[even] - mixedReal;
                    imag[odd] = imag[even] - mixedImag;
                    real[even] += mixedReal;
                    imag[even] += mixedImag;
                }
            }
        }
    }
}
