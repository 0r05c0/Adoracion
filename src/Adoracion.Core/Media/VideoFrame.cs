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

namespace Adoracion.Core.Media;

/// <summary>
/// One decoded video frame in top-down BGRA.
/// </summary>
public sealed class VideoFrame
{
    /// <summary>
    /// Creates a frame.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="stride">The number of bytes from one row to the next.</param>
    /// <param name="bgra">The pixel bytes. The length is at least <paramref name="height"/> times <paramref name="stride"/>.</param>
    public VideoFrame(int width, int height, int stride, byte[] bgra)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (stride <= 0)
            throw new ArgumentOutOfRangeException(nameof(stride));
        ArgumentNullException.ThrowIfNull(bgra);

        Width = width;
        Height = height;
        Stride = stride;
        Bgra = bgra;
    }

    /// <summary>
    /// Gets the width in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the height in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the byte count from one row to the next.
    /// </summary>
    public int Stride { get; }

    /// <summary>
    /// Gets the top-down BGRA pixels.
    /// </summary>
    public byte[] Bgra { get; }
}
