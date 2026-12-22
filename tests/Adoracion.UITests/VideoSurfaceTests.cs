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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Adoracion.App.Controls;
using Adoracion.Core.Media;

namespace Adoracion.UITests;

/// <summary>
/// Checks that the shared surface paints frames from any engine.
/// </summary>
public class VideoSurfaceTests
{
    /// <summary>
    /// A second frame with a different size replaces the first.
    /// </summary>
    [AvaloniaFact]
    public void Present_adopts_the_frame_size()
    {
        var surface = new VideoSurface();
        var window = new Window
        {
            Content = surface,
            Width = 320,
            Height = 240
        };
        window.Show();

        surface.Present(new VideoFrame(8, 8, 32, new byte[8 * 32]));
        Assert.Equal(8, surface.FrameWidth);
        Assert.Equal(8, surface.FrameHeight);

        surface.Present(new VideoFrame(20, 10, 80, new byte[10 * 80]));
        Assert.Equal(20, surface.FrameWidth);
        Assert.Equal(10, surface.FrameHeight);

        window.Close();
    }

    /// <summary>
    /// A second frame of the same size paints into the bitmap already on the surface.
    /// </summary>
    [AvaloniaFact]
    public void Present_reuses_the_bitmap_when_the_size_stays_the_same()
    {
        var surface = new VideoSurface();
        surface.Present(Filled(8, 8, 10));
        var held = Assert.IsType<WriteableBitmap>(surface.Snapshot());
        surface.Present(Filled(8, 8, 200));
        var latest = Assert.IsType<WriteableBitmap>(surface.Snapshot());

        Assert.Equal(8, surface.FrameWidth);
        Assert.Equal(8, surface.FrameHeight);
        Assert.True(surface.HasFrame);
        Assert.NotSame(held, latest);
        Assert.Equal(held.PixelSize, latest.PixelSize);
    }

    /// <summary>
    /// The operator preview scales a wide frame down to the miniature width.
    /// </summary>
    [AvaloniaFact]
    public void Preview_scales_a_wide_frame_to_the_miniature()
    {
        var surface = new VideoSurface();
        var window = new Window
        {
            Content = surface,
            Width = 100,
            Height = 56
        };
        window.Show();
        surface.PresentPreview(new VideoFrame(1280, 720, 1280 * 4, new byte[1280 * 720 * 4]));

        Assert.True(surface.FrameWidth > 0);
        Assert.True(surface.FrameWidth < 1280);
        Assert.True(surface.FrameHeight < 720);
        window.Close();
    }

    private static VideoFrame Filled(int width, int height, byte value)
    {
        var stride = width * 4;
        var bgra = new byte[stride * height];
        Array.Fill(bgra, value);
        return new VideoFrame(width, height, stride, bgra);
    }

    /// <summary>
    /// Clear removes the picture left behind after playback stops.
    /// </summary>
    [AvaloniaFact]
    public void Clear_removes_the_frame()
    {
        var surface = new VideoSurface();
        surface.Present(new VideoFrame(8, 8, 32, new byte[8 * 32]));

        surface.Clear();

        Assert.False(surface.HasFrame);
        Assert.Equal(0, surface.FrameWidth);
        Assert.Equal(0, surface.FrameHeight);
    }

    /// <summary>
    /// Snapshot keeps the outgoing pixels after a later Present paints a different frame.
    /// </summary>
    [AvaloniaFact]
    public void Snapshot_keeps_the_outgoing_pixels_after_the_next_present()
    {
        var surface = new VideoSurface();
        surface.Present(Filled(4, 4, 10));
        var held = Assert.IsType<WriteableBitmap>(surface.Snapshot());
        var outgoing = Pixels(held);

        surface.Present(Filled(4, 4, 200));

        Assert.Equal(outgoing, Pixels(held));
        Assert.NotEqual(outgoing, Pixels(Assert.IsType<WriteableBitmap>(surface.Snapshot())));
        Assert.Equal(10, outgoing[0]);
        Assert.Equal(255, outgoing[3]);
    }

    private static byte[] Pixels(Bitmap bitmap)
    {
        var stride = bitmap.PixelSize.Width * 4;
        var bytes = new byte[stride * bitmap.PixelSize.Height];
        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(
                new PixelRect(bitmap.PixelSize),
                handle.AddrOfPinnedObject(),
                bytes.Length,
                stride);
        }
        finally
        {
            handle.Free();
        }

        return bytes;
    }
}
