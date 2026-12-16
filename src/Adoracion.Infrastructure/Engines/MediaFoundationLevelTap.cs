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

using System.Runtime.InteropServices;
using SharpGen.Runtime;
using Vortice.MediaFoundation;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Reads PCM in front of the audio renderer. The renderer stays on the other branch of the tee.
/// </summary>
internal sealed class LevelGrabber : CallbackBase, IMFSampleGrabberSinkCallback
{
    /// <summary>Gets the sample rate the meter asks the topology to deliver.</summary>
    public const int SampleRate = 44100;

    /// <summary>Gets the channel count the meter asks the topology to deliver.</summary>
    public const int Channels = 2;

    private long _lastTicks;

    /// <summary>Occurs with a new block of levels, or with an empty list when the clock stops or pauses.</summary>
    public event Action<double[]>? Measured;

    /// <summary>
    /// Builds the float PCM type the grabber sink accepts. The topology loader resamples into it.
    /// </summary>
    /// <returns>The media type.</returns>
    public static IMFMediaType CreateMediaType()
    {
        var type = MediaFactory.MFCreateMediaType();
        type.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Audio);
        type.Set(MediaTypeAttributeKeys.Subtype, AudioFormatGuids.Float);
        type.Set(MediaTypeAttributeKeys.AudioNumChannels, (uint)Channels);
        type.Set(MediaTypeAttributeKeys.AudioSamplesPerSecond, (uint)SampleRate);
        type.Set(MediaTypeAttributeKeys.AudioBitsPerSample, 32u);
        type.Set(MediaTypeAttributeKeys.AudioBlockAlignment, (uint)(Channels * 4));
        type.Set(MediaTypeAttributeKeys.AudioAvgBytesPerSecond, (uint)(SampleRate * Channels * 4));
        return type;
    }

    /// <inheritdoc />
    public void OnClockStart(long systemTime, long clockStartOffset)
    {
    }

    /// <inheritdoc />
    public void OnClockStop(long systemTime) => PublishSilence();

    /// <inheritdoc />
    public void OnClockPause(long systemTime)
    {
        // The engine clears levels when the listener pauses. A clock pause here must not stop the meter.
    }

    /// <inheritdoc />
    public void OnClockRestart(long systemTime)
    {
    }

    /// <inheritdoc />
    public void OnClockSetRate(long systemTime, float rate)
    {
    }

    /// <inheritdoc />
    public void OnSetPresentationClock(IMFPresentationClock presentationClock)
    {
    }

    /// <inheritdoc />
    public void OnProcessSample(Guid majorMediaType, int sampleFlags, long sampleTime, long sampleDuration, Span<byte> sampleBuffer)
    {
        try
        {
            var frameBytes = Channels * 4;
            var length = Math.Min(sampleBuffer.Length, 4096 * frameBytes);
            length -= length % frameBytes;
            if (length < frameBytes * 64)
                return;

            var now = Environment.TickCount64;
            if (now - _lastTicks < 40)
                return;

            _lastTicks = now;
            var floats = new float[length / 4];
            MemoryMarshal.Cast<byte, float>(sampleBuffer[..length]).CopyTo(floats);
            Measured?.Invoke(AudioMeter.Measure(floats, Channels, SampleRate));
        }
        catch (Exception)
        {
            // The renderer is on the other branch. A meter failure must not stop it.
        }
    }

    /// <inheritdoc />
    public void OnShutdown() => PublishSilence();

    private void PublishSilence()
    {
        _lastTicks = 0;
        Measured?.Invoke([]);
    }
}
