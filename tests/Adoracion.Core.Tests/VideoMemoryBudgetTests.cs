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

using Adoracion.Core.Media;

namespace Adoracion.Core.Tests;

/// <summary>
/// Engine video on a machine under 5 GB stays inside 1280×720. A larger machine keeps the decoded size unless the playback switch asks for the cap.
/// </summary>
public class VideoMemoryBudgetTests
{
    /// <summary>
    /// Four gigabytes scales a 1080p frame to 1280×720.
    /// </summary>
    [Fact]
    public void Four_gigabytes_caps_full_hd_at_720p()
    {
        var fourGigabytes = 4L * 1024 * 1024 * 1024;
        var frame = Frame(1920, 1080);

        var capped = VideoMemoryBudget.Cap(frame, fourGigabytes);

        Assert.True(ImageMemoryBudget.IsLowRam(fourGigabytes));
        Assert.Equal(1280, capped.Width);
        Assert.Equal(720, capped.Height);
        Assert.Equal(1280 * 4, capped.Stride);
    }

    /// <summary>
    /// Eight gigabytes keeps the decoded size.
    /// </summary>
    [Fact]
    public void Eight_gigabytes_keeps_full_hd()
    {
        var eightGigabytes = 8L * 1024 * 1024 * 1024;
        var frame = Frame(1920, 1080);

        var capped = VideoMemoryBudget.Cap(frame, eightGigabytes);

        Assert.Same(frame, capped);
        Assert.Equal(1920, capped.Width);
        Assert.Equal(1080, capped.Height);
    }

    /// <summary>
    /// A frame already inside 1280×720 stays that size on a 4 GB machine.
    /// </summary>
    [Fact]
    public void A_small_frame_stays_small_on_a_low_ram_machine()
    {
        var fourGigabytes = 4L * 1024 * 1024 * 1024;
        var frame = Frame(640, 360);

        Assert.Same(frame, VideoMemoryBudget.Cap(frame, fourGigabytes));
    }

    /// <summary>
    /// Five gigabytes is the line. That size is not low RAM. One byte under it is.
    /// </summary>
    [Fact]
    public void Five_gigabytes_is_not_low_ram_for_video()
    {
        var edge = ImageMemoryBudget.LowRamThresholdBytes;
        var frame = Frame(1920, 1080);

        Assert.Same(frame, VideoMemoryBudget.Cap(frame, edge));
        Assert.Equal(1280, VideoMemoryBudget.Cap(frame, edge - 1).Width);
        Assert.False(VideoMemoryBudget.IsLocked(edge));
        Assert.True(VideoMemoryBudget.IsLocked(edge - 1));
    }

    /// <summary>
    /// Eight gigabytes scales a 1080p frame when the playback switch asks for 720p.
    /// </summary>
    [Fact]
    public void Eight_gigabytes_caps_full_hd_when_the_switch_is_on()
    {
        var eightGigabytes = 8L * 1024 * 1024 * 1024;
        var frame = Frame(1920, 1080);

        var capped = VideoMemoryBudget.Cap(frame, eightGigabytes, requested: true);

        Assert.False(ImageMemoryBudget.IsLowRam(eightGigabytes));
        Assert.Equal(1280, capped.Width);
        Assert.Equal(720, capped.Height);
    }

    private static VideoFrame Frame(int width, int height)
    {
        var stride = width * 4;
        return new VideoFrame(width, height, stride, new byte[stride * height]);
    }
}
