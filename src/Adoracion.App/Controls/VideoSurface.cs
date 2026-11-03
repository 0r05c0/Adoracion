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
using System.IO;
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
    /// Gets whether the surface is showing a frame or a still image.
    /// </summary>
    public bool HasFrame => _image.Source is not null;

    /// <summary>
    /// Copies <paramref name="frame"/> into the image and records its size. The host decides how large the surface is.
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
    }

    /// <summary>
    /// Shows a still image, the same picture the audience window shows for an image file.
    /// </summary>
    /// <param name="path">The image file.</param>
    public void ShowStill(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Clear();
            return;
        }

        var bitmap = new Bitmap(path);
        _image.Source = bitmap;
        FrameWidth = bitmap.PixelSize.Width;
        FrameHeight = bitmap.PixelSize.Height;
    }

    /// <summary>
    /// Removes the picture so the surface matches a hidden audience video.
    /// </summary>
    public void Clear()
    {
        _image.Source = null;
        FrameWidth = 0;
        FrameHeight = 0;
    }
}
