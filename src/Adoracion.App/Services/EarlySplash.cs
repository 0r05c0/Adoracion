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
/// Shows the startup splash before Avalonia creates a window, then removes it when the operator window is up.
/// The steps and the words live in <see cref="SplashStartup"/>. Win32 and X11 only paint that.
/// </summary>
internal static class EarlySplash
{
    /// <summary>Gets the card width in device-independent pixels.</summary>
    internal const int CardWidth = 480;

    /// <summary>Gets the card height in device-independent pixels.</summary>
    internal const int CardHeight = 300;

    /// <summary>Gets the corner radius in device-independent pixels.</summary>
    internal const int CornerRadius = 16;

    /// <summary>Gets the title drawn on the card.</summary>
    internal const string Title = "Adoracion";

    /// <summary>
    /// Gets whether a native splash window is on screen.
    /// </summary>
    internal static bool IsShown => OperatingSystem.IsWindows()
        ? WindowsEarlySplash.IsShown
        : OperatingSystem.IsLinux() && LinuxEarlySplash.IsShown;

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
    /// Moves the shared bar and status line to <paramref name="step"/>. Both native windows read it on their next paint.
    /// </summary>
    /// <param name="step">A <see cref="SplashStartup"/> step.</param>
    internal static void Report(int step) => SplashStartup.Report(step);

    /// <summary>
    /// Uses <paramref name="language"/> for the status line. Spanish codes start with es.
    /// </summary>
    /// <param name="language">The saved language code.</param>
    internal static void UseLanguage(string? language) => SplashStartup.UseLanguage(language);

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
