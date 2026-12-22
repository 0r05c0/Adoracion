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

using System;

namespace Adoracion.Core.Media;

/// <summary>
/// Caps engine video output at 1280×720.
/// A machine under 5 GB always uses the cap. A larger machine uses it when the playback switch is on.
/// </summary>
public static class VideoMemoryBudget
{
    /// <summary>
    /// Gets the widest frame delivered on a machine under <see cref="ImageMemoryBudget.LowRamThresholdBytes"/>.
    /// </summary>
    public const int LowRamWidth = 1280;

    /// <summary>
    /// Gets the tallest frame delivered on a machine under <see cref="ImageMemoryBudget.LowRamThresholdBytes"/>.
    /// </summary>
    public const int LowRamHeight = 720;

    /// <summary>
    /// Returns whether the 720p cap is locked on. A machine under 5 GB cannot turn it off.
    /// </summary>
    /// <param name="availableBytes">The bytes available to the process. Tests pass this. The app reads the runtime.</param>
    /// <returns>True under 5 GB.</returns>
    public static bool IsLocked(long? availableBytes = null) =>
        ImageMemoryBudget.IsLowRam(availableBytes ?? ImageMemoryBudget.AvailableBytes());

    /// <summary>
    /// Returns whether the engine should publish a 720p frame.
    /// </summary>
    /// <param name="availableBytes">The bytes available to the process.</param>
    /// <param name="requested">True when the playback switch is on.</param>
    /// <returns>True when the machine is under 5 GB or the switch is on.</returns>
    public static bool ShouldCap(long availableBytes, bool requested) =>
        ImageMemoryBudget.IsLowRam(availableBytes) || requested;

    /// <summary>
    /// Returns the frame the engine should publish. Low RAM, or <paramref name="requested"/>, scales a larger picture down to fit 1280×720.
    /// </summary>
    /// <param name="frame">The decoded frame.</param>
    /// <param name="availableBytes">The bytes available to the process. Tests pass this. The app reads the runtime.</param>
    /// <param name="requested">True when the playback switch asks for the cap on a larger machine.</param>
    /// <returns><paramref name="frame"/> when no cap applies, otherwise a scaled copy.</returns>
    public static VideoFrame Cap(VideoFrame frame, long? availableBytes = null, bool requested = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var bytes = availableBytes ?? ImageMemoryBudget.AvailableBytes();
        if (!ShouldCap(bytes, requested))
            return frame;

        var (width, height) = Fit(frame.Width, frame.Height);
        if (width == frame.Width && height == frame.Height)
            return frame;

        return Scale(frame, width, height);
    }

    /// <summary>
    /// Returns a size that fits inside 1280×720 and keeps the aspect ratio.
    /// </summary>
    /// <param name="width">The decoded width.</param>
    /// <param name="height">The decoded height.</param>
    /// <returns>The capped size.</returns>
    public static (int Width, int Height) Fit(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return (width, height);

        if (width <= LowRamWidth && height <= LowRamHeight)
            return (width, height);

        var scale = Math.Min(LowRamWidth / (double)width, LowRamHeight / (double)height);
        var cappedWidth = Math.Max(1, (int)Math.Round(width * scale));
        var cappedHeight = Math.Max(1, (int)Math.Round(height * scale));
        return (cappedWidth, cappedHeight);
    }

    /// <summary>
    /// Copies <paramref name="frame"/> into a nearest-neighbor picture of <paramref name="width"/> by <paramref name="height"/>.
    /// </summary>
    /// <param name="frame">The source frame.</param>
    /// <param name="width">The destination width.</param>
    /// <param name="height">The destination height.</param>
    /// <returns>The scaled frame. The same instance is returned when the size already matches.</returns>
    public static VideoFrame Scale(VideoFrame frame, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));

        if (width == frame.Width && height == frame.Height)
            return frame;

        var stride = width * 4;
        var bgra = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var sourceY = y * frame.Height / height;
            var sourceRow = sourceY * frame.Stride;
            var destRow = y * stride;
            for (var x = 0; x < width; x++)
            {
                var sourceX = x * frame.Width / width;
                var from = sourceRow + (sourceX * 4);
                var to = destRow + (x * 4);
                bgra[to] = frame.Bgra[from];
                bgra[to + 1] = frame.Bgra[from + 1];
                bgra[to + 2] = frame.Bgra[from + 2];
                bgra[to + 3] = frame.Bgra[from + 3];
            }
        }

        return new VideoFrame(width, height, stride, bgra);
    }
}
