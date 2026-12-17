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
        Assert.Equal(480, EarlySplash.Scaled(EarlySplash.CardWidth, 1));
        Assert.Equal(960, EarlySplash.Scaled(EarlySplash.CardWidth, 2));
        Assert.Equal(1, EarlySplash.Scaled(1, 0.1));
    }

    /// <summary>
    /// Each startup step has a sentence in both languages, and the bar fills as the steps advance.
    /// </summary>
    [Fact]
    public void Steps_name_what_is_loading()
    {
        Assert.Equal("Starting Avalonia...", SplashStartup.Text(SplashStartup.Avalonia, "en"));
        Assert.Equal("Cargando configuración...", SplashStartup.Text(SplashStartup.Settings, "es"));
        Assert.Equal("Applying theme...", SplashStartup.Text(SplashStartup.Theme, "en-US"));
        Assert.Equal("Inicializando interfaz...", SplashStartup.Text(SplashStartup.Interface, "es-AR"));
        Assert.Equal("Loading media...", SplashStartup.Text(SplashStartup.Media, "en"));
        Assert.Equal("Preparando visualizador...", SplashStartup.Text(SplashStartup.Visualizer, "es"));
        Assert.Equal("Initializing interface...", SplashStartup.TextForKey("Splash_InitUI"));
        Assert.Equal("Loading hymn files...", SplashStartup.TextForKey("Splash_Hymns"));
        Assert.Equal("Splash_Missing", SplashStartup.TextForKey("Splash_Missing"));
        Assert.Equal(16, SplashStartup.PercentFor(SplashStartup.Avalonia));
        Assert.Equal(100, SplashStartup.PercentFor(SplashStartup.Visualizer));

        var start = SplashStartup.Place(480, 300, 16);
        var done = SplashStartup.Place(480, 300, 100);
        Assert.True(start.FillWidth > 0 && start.FillWidth < start.BarWidth);
        Assert.Equal(start.BarWidth, done.FillWidth);
        Assert.True(start.BarY > start.StatusCenter);
        var top = SplashStartup.Gradient(0, 300);
        var bottom = SplashStartup.Gradient(299, 300);
        Assert.True(top.B > bottom.B);
    }

    /// <summary>
    /// The splash logo is the AppIcon path, filled, with the screen left open.
    /// </summary>
    [Fact]
    public void Splash_logo_is_the_app_icon_path()
    {
        var root = FindRepositoryRoot();
        var icons = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Themes", "Icons.axaml"));
        var start = icons.IndexOf("x:Key=\"AppIcon\">", StringComparison.Ordinal);
        var end = icons.IndexOf("</StreamGeometry>", start, StringComparison.Ordinal);
        var path = icons[(start + "x:Key=\"AppIcon\">".Length)..end];
        Assert.Equal(Compact(path), Compact(SplashMark.Geometry));
        Assert.Equal(0, SplashMark.Alpha(2, 2, 160, 140));
        Assert.True(SplashMark.Alpha(80, 21, 160, 140) > 200);
        Assert.Equal(0, SplashMark.Alpha(80, 128, 160, 140));
    }

    private static string Compact(string text)
    {
        var compact = new System.Text.StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (!char.IsWhiteSpace(character))
                compact.Append(character);
        }

        return compact.ToString();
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
        var avalonia = program.IndexOf("EarlySplash.Report(SplashStartup.Avalonia)", StringComparison.Ordinal);
        var shortcut = program.IndexOf("WindowsMediaIdentity.EnsureShortcut()", StringComparison.Ordinal);
        var start = program.IndexOf("StartWithClassicDesktopLifetime", StringComparison.Ordinal);
        Assert.True(prepare >= 0 && show > prepare && avalonia > show && shortcut > avalonia && start > shortcut);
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
