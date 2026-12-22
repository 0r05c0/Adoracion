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
using Adoracion.App.Media;
using Adoracion.Core.Media;

namespace Adoracion.App.Controls;

/// <summary>
/// Paints a <see cref="VideoFrame"/> from whichever engine is playing.
/// </summary>
public class VideoSurface : UserControl
{
    private readonly Image _image = new() { Stretch = Avalonia.Media.Stretch.Uniform };
    private readonly StillImageLoader _stills = new();
    private Bitmap? _leased;
    private WriteableBitmap? _video;
    private VideoFrame? _lastFrame;
    private byte[] _opaqueRow = [];
    private bool _showingStill;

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
    /// The same bitmap is reused while the frame size stays the same.
    /// </summary>
    /// <param name="frame">The BGRA frame.</param>
    public void Present(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        PresentCore(frame);
    }

    /// <summary>
    /// Copies a cheaper picture for the operator miniature. The frame is scaled to this control's pixel width.
    /// </summary>
    /// <param name="frame">The BGRA frame.</param>
    public void PresentPreview(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var width = PreviewPixelWidth();
        if (width >= frame.Width)
        {
            PresentCore(frame);
            return;
        }

        var height = Math.Max(1, (int)Math.Round(frame.Height * (width / (double)frame.Width)));
        PresentCore(VideoMemoryBudget.Scale(frame, width, height));
    }

    /// <summary>
    /// Shows a still image, decoded to this control's width so the miniature does not keep the full photo.
    /// </summary>
    /// <param name="path">The image file.</param>
    public void ShowStill(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Clear();
            return;
        }

        var bitmap = _stills.Load(path, PreviewPixelWidth());
        if (bitmap is null)
        {
            Clear();
            return;
        }

        var previous = _leased;
        _leased = bitmap;
        _showingStill = true;
        _image.Source = bitmap;
        FrameWidth = bitmap.PixelSize.Width;
        FrameHeight = bitmap.PixelSize.Height;
        if (ReferenceEquals(previous, bitmap))
            _stills.Release(bitmap);
        else if (previous is not null)
            _stills.Release(previous);
    }

    /// <summary>
    /// Removes a still image and leaves a video frame in place.
    /// </summary>
    public void ClearStill()
    {
        if (!_showingStill)
            return;

        Clear();
    }

    /// <summary>
    /// Gets a copy of the picture currently on the surface, so a fade can hold it while the next video starts.
    /// The live bitmap is reused for later frames, so the fade cannot share it.
    /// </summary>
    /// <returns>The current bitmap copy, or null when the surface is empty.</returns>
    public Bitmap? Snapshot()
    {
        if (_image.Source is not Bitmap source)
            return null;

        if (_lastFrame is not null && !_showingStill)
            return CopyFrame(_lastFrame);

        return source;
    }

    /// <summary>
    /// Removes the picture so the surface matches a hidden audience video.
    /// </summary>
    public void Clear()
    {
        _showingStill = false;
        DropLease();
        _image.Source = null;
        _video = null;
        _lastFrame = null;
        FrameWidth = 0;
        FrameHeight = 0;
    }

    private void PresentCore(VideoFrame frame)
    {
        // RV32 and RGB32 leave the alpha byte unused, often zero. Premultiplied compositing then adds the picture to the destination, which turns the frame white on a light fill.
        var size = new PixelSize(frame.Width, frame.Height);
        if (_video is null || _video.PixelSize != size)
        {
            _video = new WriteableBitmap(
                size,
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Opaque);
        }

        using (var buffer = _video.Lock())
        {
            var rowBytes = Math.Min(frame.Stride, buffer.RowBytes);
            if (_opaqueRow.Length < rowBytes)
                _opaqueRow = new byte[rowBytes];

            for (var row = 0; row < frame.Height; row++)
            {
                Buffer.BlockCopy(frame.Bgra, row * frame.Stride, _opaqueRow, 0, rowBytes);
                for (var column = 3; column < rowBytes; column += 4)
                    _opaqueRow[column] = 255;

                Marshal.Copy(_opaqueRow, 0, buffer.Address + (row * buffer.RowBytes), rowBytes);
            }
        }

        DropLease();
        _showingStill = false;
        if (!ReferenceEquals(_image.Source, _video))
            _image.Source = _video;
        else
            _image.InvalidateVisual();

        _lastFrame = frame;
        FrameWidth = frame.Width;
        FrameHeight = frame.Height;
    }

    private static WriteableBitmap CopyFrame(VideoFrame frame)
    {
        var copy = new WriteableBitmap(
            new PixelSize(frame.Width, frame.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque);
        using var buffer = copy.Lock();
        var rowBytes = Math.Min(frame.Stride, buffer.RowBytes);
        var opaqueRow = new byte[rowBytes];
        for (var row = 0; row < frame.Height; row++)
        {
            Buffer.BlockCopy(frame.Bgra, row * frame.Stride, opaqueRow, 0, rowBytes);
            for (var column = 3; column < rowBytes; column += 4)
                opaqueRow[column] = 255;

            Marshal.Copy(opaqueRow, 0, buffer.Address + (row * buffer.RowBytes), rowBytes);
        }

        return copy;
    }

    private int PreviewPixelWidth()
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (scale <= 0)
            scale = 1;

        var width = (int)Math.Round(Bounds.Width * scale);
        return width > 0 ? width : ImageMemoryBudget.PreviewFallbackWidth;
    }

    private void DropLease()
    {
        if (_leased is null)
            return;

        var leased = _leased;
        _leased = null;
        _stills.Release(leased);
    }
}
