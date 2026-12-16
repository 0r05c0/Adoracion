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
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Themes;

namespace Adoracion.UITests;

/// <summary>
/// Built-in light and dark, a skin that moves buttons, and a theme that fails to load.
/// </summary>
public class ThemeApplyTests
{
    /// <summary>
    /// Light turns the window background light, and dark puts it back.
    /// </summary>
    [AvaloniaFact]
    public void Light_and_dark_recolor_the_background()
    {
        var applier = new AvaloniaThemeApplier(new NoLog(), new CountingDialog());
        try
        {
            Assert.True(applier.Apply(new ThemeChoice(ThemeMode.Light, null)).Applied);
            Assert.Equal(Color.Parse("#f6f6f8"), Background());
            Assert.Equal(Color.Parse("#f6f6f8"), Brush("SettingsPageBackground"));

            Assert.True(applier.Apply(new ThemeChoice(ThemeMode.Dark, null)).Applied);
            Assert.Equal(Color.Parse("#1a1f2e"), Background());
            Assert.Equal(Color.Parse("#111521"), Brush("SettingsPageBackground"));
        }
        finally
        {
            applier.Apply(new ThemeChoice(ThemeMode.Dark, null));
        }
    }

    /// <summary>
    /// Compact Vertical stacks play above stop and turns the primary color green.
    /// </summary>
    [AvaloniaFact]
    public void Compact_vertical_moves_play_above_stop()
    {
        var sample = FindSample();
        var folder = Path.Combine(Path.GetTempPath(), "adoracion-skin-" + Guid.NewGuid().ToString("N"), "CompactVertical");
        Directory.CreateDirectory(folder);
        var copy = Path.Combine(folder, "CompactVertical.axaml");
        File.Copy(sample, copy);

        var applier = new AvaloniaThemeApplier(new NoLog(), new CountingDialog());
        try
        {
            Assert.True(applier.Apply(new ThemeChoice(ThemeMode.Dark, copy)).Applied);
            Assert.True(Application.Current!.TryGetResource("Primary", null, out var primary));
            Assert.Equal(Color.Parse("#22c55e"), ((SolidColorBrush)primary!).Color);

            Assert.True(Application.Current.TryGetResource("TransportBarTheme", null, out var resource));
            var bar = new TransportBar { Theme = (ControlTheme)resource!, Width = 80, Height = 120 };
            var window = new Window { Content = bar, Width = 120, Height = 180 };
            window.Show();
            var play = bar.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_PlayPause");
            var stop = bar.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_Stop");
            Assert.True(play.Bounds.Y < stop.Bounds.Y);
            window.Close();
        }
        finally
        {
            applier.Apply(new ThemeChoice(ThemeMode.Dark, null));
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }

    /// <summary>
    /// A broken file reports one error and leaves the dark background in place.
    /// </summary>
    [AvaloniaFact]
    public void A_broken_theme_reports_the_error_and_stays_dark()
    {
        var folder = Path.Combine(Path.GetTempPath(), "adoracion-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "broken.axaml");
        File.WriteAllText(file, "<Styles><x:String");
        var dialogs = new CountingDialog();
        var applier = new AvaloniaThemeApplier(new NoLog(), dialogs);
        try
        {
            var result = applier.Apply(new ThemeChoice(ThemeMode.Dark, file));
            Assert.False(result.Applied);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
            Assert.Equal(1, dialogs.Errors);
            Assert.Equal(Color.Parse("#1a1f2e"), Background());
        }
        finally
        {
            applier.Apply(new ThemeChoice(ThemeMode.Dark, null));
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Color Background() => Brush("AppBackground");

    private static Color Brush(string key)
    {
        Assert.True(Application.Current!.TryGetResource(key, null, out var brush));
        return ((SolidColorBrush)brush!).Color;
    }

    private static string FindSample()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var sample = Path.Combine(directory.FullName, "docs", "themes", "examples", "CompactVertical", "CompactVertical.axaml");
            if (File.Exists(sample))
                return sample;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the Compact Vertical sample.");
    }

    private sealed class NoLog : ILoggingService
    {
        public void Log(string message)
        {
        }
    }

    private sealed class CountingDialog : IDialogService
    {
        public int Errors { get; private set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title)
        {
            Errors++;
            return Task.FromResult(DialogOutcome.Accept);
        }
    }
}
