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
/// Still images decode to the screen width, and a machine under 5 GB stays at 1920 with a smaller cache.
/// </summary>
public class ImageMemoryBudgetTests
{
    /// <summary>
    /// Four gigabytes caps a 4K screen at 1920 and keeps two decoded copies.
    /// </summary>
    [Fact]
    public void Four_gigabytes_caps_a_wide_screen_at_1920()
    {
        var fourGigabytes = 4L * 1024 * 1024 * 1024;

        Assert.True(ImageMemoryBudget.IsLowRam(fourGigabytes));
        Assert.Equal(ImageMemoryBudget.LowRamWidth, ImageMemoryBudget.DecodeWidth(3840, fourGigabytes));
        Assert.Equal(2, ImageMemoryBudget.CacheLimit(fourGigabytes));
    }

    /// <summary>
    /// Eight gigabytes keeps the screen width and four decoded copies.
    /// </summary>
    [Fact]
    public void Eight_gigabytes_keeps_the_screen_width()
    {
        var eightGigabytes = 8L * 1024 * 1024 * 1024;

        Assert.False(ImageMemoryBudget.IsLowRam(eightGigabytes));
        Assert.Equal(3840, ImageMemoryBudget.DecodeWidth(3840, eightGigabytes));
        Assert.Equal(4, ImageMemoryBudget.CacheLimit(eightGigabytes));
    }

    /// <summary>
    /// An unknown width decodes at 1920, the same fallback the audience window uses before it is placed.
    /// </summary>
    [Fact]
    public void An_unknown_width_decodes_at_1920()
    {
        Assert.Equal(ImageMemoryBudget.LowRamWidth, ImageMemoryBudget.DecodeWidth(0, 8L * 1024 * 1024 * 1024));
    }

    /// <summary>
    /// Five gigabytes is the line. That size is not low RAM. One byte under it is.
    /// </summary>
    [Fact]
    public void Five_gigabytes_is_not_low_ram()
    {
        var edge = ImageMemoryBudget.LowRamThresholdBytes;

        Assert.False(ImageMemoryBudget.IsLowRam(edge));
        Assert.True(ImageMemoryBudget.IsLowRam(edge - 1));
        Assert.Equal(4, ImageMemoryBudget.CacheLimit(edge));
        Assert.Equal(3840, ImageMemoryBudget.DecodeWidth(3840, edge));
    }

    /// <summary>
    /// A preview that is already small stays at that width on a 4 GB machine.
    /// </summary>
    [Fact]
    public void A_small_preview_stays_small_on_a_low_ram_machine()
    {
        var fourGigabytes = 4L * 1024 * 1024 * 1024;

        Assert.Equal(200, ImageMemoryBudget.DecodeWidth(200, fourGigabytes));
        Assert.Equal(480, ImageMemoryBudget.PreviewFallbackWidth);
    }
}
