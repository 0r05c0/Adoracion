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
/// Decoders pad coded frames to a block size, so a 1080 line picture arrives 1088 lines tall and the extra lines are uninitialized (green).
/// This finds the part of a decoded frame that is picture.
/// </summary>
public static class VideoPadding
{
    /// <summary>
    /// The most lines or columns a decoder adds. Larger differences are a real size change, not padding.
    /// </summary>
    public const int MaxPadding = 32;

    /// <summary>
    /// Returns the size to show from a decoded frame.
    /// </summary>
    /// <param name="width">The decoded frame width.</param>
    /// <param name="height">The decoded frame height.</param>
    /// <param name="displayWidth">The picture width the file declares, or 0 when unknown.</param>
    /// <param name="displayHeight">The picture height the file declares, or 0 when unknown.</param>
    /// <returns>The display size when it differs from the frame only by padding, otherwise the frame size.</returns>
    public static (int Width, int Height) Visible(int width, int height, int displayWidth, int displayHeight)
    {
        var visibleWidth = Trim(width, displayWidth);
        var visibleHeight = Trim(height, displayHeight);
        return (visibleWidth, visibleHeight);
    }

    private static int Trim(int frame, int display) =>
        display > 0 && display <= frame && frame - display <= MaxPadding ? display : frame;
}
