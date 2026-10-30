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
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Adoracion.Core.Media;

namespace Adoracion.App.Controls;

/// <summary>
/// Paints a <see cref="VideoFrame"/> from whichever engine is playing.
/// </summary>
public class VideoSurface : UserControl
{
    private readonly Image _image = new() { Stretch = Avalonia.Media.Stretch.Uniform };

    /// <summary>
    /// Creates an empty surface.
    /// </summary>
    public VideoSurface()
    {
        Content = _image;
    }

    /// <summary>
    /// Gets the width of the frame most recently presented.
    /// </summary>
    public int FrameWidth { get; private set; }

    /// <summary>
    /// Gets the height of the frame most recently presented.
    /// </summary>
    public int FrameHeight { get; private set; }

    /// <summary>
    /// Copies <paramref name="frame"/> into the image and adopts its size.
    /// </summary>
    /// <param name="frame">The BGRA frame.</param>
    public void Present(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var bitmap = new WriteableBitmap(
            new PixelSize(frame.Width, frame.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);
        using (var buffer = bitmap.Lock())
        {
            var rowBytes = Math.Min(frame.Stride, buffer.RowBytes);
            for (var row = 0; row < frame.Height; row++)
            {
                Marshal.Copy(frame.Bgra, row * frame.Stride, buffer.Address + (row * buffer.RowBytes), rowBytes);
            }
        }

        _image.Source = bitmap;
        FrameWidth = frame.Width;
        FrameHeight = frame.Height;
        Width = frame.Width;
        Height = frame.Height;
    }
}
