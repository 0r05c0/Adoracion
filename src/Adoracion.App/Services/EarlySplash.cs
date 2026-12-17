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

namespace Adoracion.App.Services;

/// <summary>
/// Shows a plain card before Avalonia finishes loading, then removes it once the themed splash is on screen.
/// </summary>
internal static class EarlySplash
{
    /// <summary>Gets the card width in device-independent pixels. It matches the splash card.</summary>
    internal const int CardWidth = 400;

    /// <summary>Gets the card height in device-independent pixels. It matches the splash card.</summary>
    internal const int CardHeight = 268;

    /// <summary>Gets the corner radius in device-independent pixels. It matches <c>Radius_Card</c>.</summary>
    internal const int CornerRadius = 12;

    /// <summary>Gets the border thickness in device-independent pixels.</summary>
    internal const int BorderThickness = 2;

    /// <summary>Gets the progress track width in device-independent pixels.</summary>
    internal const int BarWidth = 240;

    /// <summary>Gets the progress track height in device-independent pixels.</summary>
    internal const int BarHeight = 4;

    /// <summary>Gets the title drawn on the card. The themed splash uses the same word.</summary>
    internal const string Title = "Adoracion";

    // The default dark splash. Themes are not loaded yet, so the card cannot read DarkTheme.axaml.
    internal const byte BackgroundRed = 0x1a;
    internal const byte BackgroundGreen = 0x1f;
    internal const byte BackgroundBlue = 0x2e;
    internal const byte PrimaryRed = 0x1e;
    internal const byte PrimaryGreen = 0x4d;
    internal const byte PrimaryBlue = 0xdc;
    internal const byte TrackRed = 0x2d;
    internal const byte TrackGreen = 0x35;
    internal const byte TrackBlue = 0x48;

    /// <summary>
    /// Shows the card. A failure leaves startup on the themed splash alone.
    /// </summary>
    internal static void Show()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                WindowsEarlySplash.Show();
            else if (OperatingSystem.IsLinux())
                LinuxEarlySplash.Show();
        }
        catch (Exception)
        {
            Close();
        }
    }

    /// <summary>
    /// Removes the card. Safe when <see cref="Show"/> did not open one.
    /// </summary>
    internal static void Close()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                WindowsEarlySplash.Close();
            else if (OperatingSystem.IsLinux())
                LinuxEarlySplash.Close();
        }
        catch (Exception)
        {
            // The themed splash is already up. A stuck plain window is closed with the process.
        }
    }

    /// <summary>
    /// Returns the scale for <paramref name="dpi"/>. Anything below 96 dpi stays at one.
    /// </summary>
    /// <param name="dpi">The screen DPI. Zero and negative values stay at one.</param>
    /// <returns>The multiplier from device-independent pixels to device pixels.</returns>
    internal static double ScaleOf(int dpi) => dpi < 96 ? 1d : dpi / 96d;

    /// <summary>
    /// Converts <paramref name="dip"/> to device pixels. The result is at least one pixel.
    /// </summary>
    /// <param name="dip">A size in device-independent pixels.</param>
    /// <param name="scale">The multiplier from <see cref="ScaleOf"/>.</param>
    /// <returns>The device-pixel size.</returns>
    internal static int Scaled(int dip, double scale)
    {
        if (scale < 1)
            scale = 1;

        var pixels = (int)Math.Round(dip * scale);
        return pixels < 1 ? 1 : pixels;
    }
}
