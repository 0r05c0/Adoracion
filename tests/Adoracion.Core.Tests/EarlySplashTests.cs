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
using System.IO;
using Adoracion.App.Services;

namespace Adoracion.Core.Tests;

/// <summary>
/// The plain splash card is shown before Avalonia, and its size follows the screen DPI.
/// </summary>
public class EarlySplashTests
{
    /// <summary>
    /// Closing a card that was never shown does nothing.
    /// </summary>
    [Fact]
    public void Closing_before_show_does_not_throw()
    {
        EarlySplash.Close();
    }

    /// <summary>
    /// 96 dpi is one. A denser screen grows the card. A missing DPI stays at one.
    /// </summary>
    [Fact]
    public void Scale_follows_dpi_and_keeps_a_pixel()
    {
        Assert.Equal(1d, EarlySplash.ScaleOf(0));
        Assert.Equal(1d, EarlySplash.ScaleOf(96));
        Assert.Equal(2d, EarlySplash.ScaleOf(192));
        Assert.Equal(400, EarlySplash.Scaled(EarlySplash.CardWidth, 1));
        Assert.Equal(800, EarlySplash.Scaled(EarlySplash.CardWidth, 2));
        Assert.Equal(1, EarlySplash.Scaled(1, 0.1));
    }

    /// <summary>
    /// The border keeps a curve. A radius eaten by the border stays one pixel.
    /// </summary>
    [Fact]
    public void Inner_radius_follows_the_border()
    {
        Assert.Equal(10, EarlySplash.InnerRadius(12, 2));
        Assert.Equal(1, EarlySplash.InnerRadius(2, 2));
    }

    /// <summary>
    /// The progress piece slides along the track and never paints past it.
    /// </summary>
    [Fact]
    public void Indicator_moves_inside_the_track()
    {
        const int trackX = 100;
        const int trackWidth = 240;
        var segment = trackWidth / 3;
        var atLeft = EarlySplash.Indicator(trackX, trackWidth, segment);
        var moved = EarlySplash.Indicator(trackX, trackWidth, segment + 40);
        Assert.Equal(trackX, atLeft.X);
        Assert.Equal(segment, atLeft.Width);
        Assert.Equal(trackX + 40, moved.X);
        Assert.Equal(0, EarlySplash.Indicator(trackX, trackWidth, 0).Width);

        for (var phase = 0; phase < 800; phase++)
        {
            var span = EarlySplash.Indicator(trackX, trackWidth, phase);
            Assert.True(span.Width == 0 || span.X >= trackX);
            Assert.True(span.X + span.Width <= trackX + trackWidth);
        }
    }

    /// <summary>
    /// Main shows the plain card after the process id is set and before Avalonia starts.
    /// The Start Menu shortcut is written after that card, so it does not delay the first paint.
    /// </summary>
    [Fact]
    public void Startup_shows_the_plain_card_before_Avalonia()
    {
        var root = FindRepositoryRoot();
        var program = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Program.cs"));
        var prepare = program.IndexOf("WindowsMediaIdentity.Prepare()", StringComparison.Ordinal);
        var show = program.IndexOf("EarlySplash.Show()", StringComparison.Ordinal);
        var shortcut = program.IndexOf("WindowsMediaIdentity.EnsureShortcut()", StringComparison.Ordinal);
        var start = program.IndexOf("StartWithClassicDesktopLifetime", StringComparison.Ordinal);
        Assert.True(prepare >= 0 && show > prepare && shortcut > show && start > shortcut);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }
}
