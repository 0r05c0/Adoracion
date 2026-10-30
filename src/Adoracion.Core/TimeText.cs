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

namespace Adoracion.Core;

/// <summary>
/// Formats a playback position for the transport display.
/// </summary>
public static class TimeText
{
    /// <summary>
    /// Formats <paramref name="milliseconds"/> as <c>mm:ss</c>, or <c>hh:mm:ss</c> from one hour upward.
    /// </summary>
    /// <param name="milliseconds">The position. Negative values are shown as zero.</param>
    /// <returns>The display text.</returns>
    public static string Format(long milliseconds)
    {
        if (milliseconds < 0)
            milliseconds = 0;

        var time = TimeSpan.FromMilliseconds(milliseconds);
        if (time.TotalHours >= 1)
        {
            var hours = (int)time.TotalHours;
            return $"{hours:00}:{time.Minutes:00}:{time.Seconds:00}";
        }

        return time.ToString(@"mm\:ss");
    }
}
