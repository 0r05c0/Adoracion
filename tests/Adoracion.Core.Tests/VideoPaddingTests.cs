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
/// A decoder pads frames to a block size, and the padding lines must not be shown.
/// </summary>
public class VideoPaddingTests
{
    /// <summary>
    /// A 1080 line picture decoded as 1088 lines shows 1080 lines.
    /// </summary>
    [Fact]
    public void Padding_lines_below_the_picture_are_dropped()
    {
        Assert.Equal((1920, 1080), VideoPadding.Visible(1920, 1088, 1920, 1080));
        Assert.Equal((1280, 720), VideoPadding.Visible(1280, 720, 1280, 720));
    }

    /// <summary>
    /// Padding on both axes is dropped.
    /// </summary>
    [Fact]
    public void Padding_on_the_right_is_dropped_too()
    {
        Assert.Equal((1918, 1080), VideoPadding.Visible(1920, 1088, 1918, 1080));
    }

    /// <summary>
    /// An unknown size, a larger declared size, or a large difference is not padding, so the frame is kept whole.
    /// </summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2000, 1200)]
    [InlineData(1280, 720)]
    public void A_size_that_is_not_padding_keeps_the_frame(int displayWidth, int displayHeight)
    {
        Assert.Equal((1920, 1088), VideoPadding.Visible(1920, 1088, displayWidth, displayHeight));
    }
}
