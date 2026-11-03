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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
}
