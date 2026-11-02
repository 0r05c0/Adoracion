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

namespace Adoracion.IntegrationTests;

internal static class VideoFrameAssert
{
    /// <summary>
    /// The frame is 1920 by 1080, and its first and last lines are red. A padded decoder frame ends in green lines.
    /// </summary>
    public static void IsRedPicture(VideoFrame? frame)
    {
        Assert.NotNull(frame);
        Assert.Equal(1920, frame.Width);
        Assert.Equal(1080, frame.Height);
        foreach (var row in new[] { 0, frame.Height - 1 })
        {
            var offset = (row * frame.Stride) + (frame.Width / 2 * 4);
            var blue = frame.Bgra[offset];
            var green = frame.Bgra[offset + 1];
            var red = frame.Bgra[offset + 2];
            Assert.True(red > 180 && green < 90 && blue < 90, $"row {row} is not red: b={blue} g={green} r={red}");
        }
    }
}
