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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Themes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Theme metadata, discovery, and the saved name and mode.
/// </summary>
public class ThemeCatalogTests
{
    /// <summary>
    /// The reader keeps the three keys, trims them, and rejects a file with no name or no mode.
    /// </summary>
    [Fact]
    public void Reader_keeps_keys_and_rejects_a_missing_name_or_mode()
    {
        var read = ThemeManifestReader.TryRead(
            """
            <x:String x:Key="ThemeName">  Compact Vertical  </x:String>
            <x:String x:Key="ThemeAuthor">  Ada  </x:String>
            <x:String x:Key="ThemeMode">  Light  </x:String>
            """,
            "compact.axaml");

        Assert.NotNull(read);
        Assert.Equal("Compact Vertical", read.Name);
        Assert.Equal("Ada", read.Author);
        Assert.Equal(ThemeMode.Light, read.Mode);
        Assert.Equal("compact.axaml", read.FilePath);

        var unknownAuthor = ThemeManifestReader.TryRead(
            """
            <x:String x:Key="ThemeName">Plain</x:String>
            <x:String x:Key="ThemeMode">Dark</x:String>
            """,
            "plain.axaml");
        Assert.Equal("Unknown", unknownAuthor!.Author);

        Assert.Null(ThemeManifestReader.TryRead("<x:String x:Key=\"ThemeMode\">Dark</x:String>", "noname.axaml"));
        Assert.Null(ThemeManifestReader.TryRead("<x:String x:Key=\"ThemeName\">Plain</x:String>", "nomode.axaml"));
        Assert.Null(ThemeManifestReader.TryRead("<x:String x:Key=\"ThemeName\"> </x:String><x:String x:Key=\"ThemeMode\">Dark</x:String>", "blank.axaml"));
    }

    /// <summary>
    /// Discovery skips a missing root, an empty file, and a file that cannot be read.
    /// The first path in natural order wins a duplicate name and mode.
    /// </summary>
    [Fact]
    public void Catalog_skips_bad_files_and_keeps_the_first_duplicate()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-themes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "2second"));
        Directory.CreateDirectory(Path.Combine(root, "10first"));
        Directory.CreateDirectory(Path.Combine(root, "empty"));
        File.WriteAllText(Path.Combine(root, "2second", "skin.axaml"), Theme("Shared", "Dark", "Second"));
        File.WriteAllText(Path.Combine(root, "10first", "skin.axaml"), Theme("Shared", "Dark", "First"));
        File.WriteAllText(Path.Combine(root, "10first", "light.axaml"), Theme("Shared", "Light", "Light"));
        File.WriteAllText(Path.Combine(root, "empty", "blank.axaml"), string.Empty);
        File.CreateSymbolicLink(Path.Combine(root, "empty", "broken.axaml"), Path.Combine(root, "missing-target.axaml"));

        var logger = new ListLog();
        var found = new ThemeCatalog(logger).Discover(new[] { root, Path.Combine(root, "does-not-exist") });

        var dark = Assert.Single(found, item => item.Name == "Shared" && item.Mode == ThemeMode.Dark);
        Assert.Contains("2second", dark.FilePath, StringComparison.Ordinal);
        Assert.Contains(found, item => item.Name == "Shared" && item.Mode == ThemeMode.Light);
        Assert.Contains(logger.Lines, line => line.Contains("broken.axaml", StringComparison.Ordinal));
        Assert.DoesNotContain(found, item => item.FilePath.Contains("blank.axaml", StringComparison.Ordinal));

        Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Resolve follows the saved name and mode, and an unknown mode string is dark.
    /// </summary>
    [Fact]
    public void Resolve_uses_the_saved_mode_or_the_only_available_file()
    {
        var dark = new ThemeManifest("Forest", "Ada", ThemeMode.Dark, "forest-dark.axaml");
        var light = new ThemeManifest("Forest", "Ada", ThemeMode.Light, "forest-light.axaml");
        var onlyLight = new ThemeManifest("Dawn", "Ada", ThemeMode.Light, "dawn.axaml");
        var catalog = new[] { dark, light, onlyLight };

        Assert.Equal(new ThemeChoice(ThemeMode.Dark, null), ThemeSelection.Resolve("default", "Dark", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Light, null), ThemeSelection.Resolve("Default", "Light", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Light, "forest-light.axaml"), ThemeSelection.Resolve("Forest", "Light", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Light, "dawn.axaml"), ThemeSelection.Resolve("Dawn", "Dark", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Dark, null), ThemeSelection.Resolve("Missing", "Dark", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Light, null), ThemeSelection.Resolve("  ", "Light", catalog));
        Assert.Equal(new ThemeChoice(ThemeMode.Dark, null), ThemeSelection.Resolve("default", "nope", catalog));
    }

    /// <summary>
    /// Default offers both modes. A custom name offers only the modes it has files for.
    /// </summary>
    [Fact]
    public void Available_modes_follow_the_files()
    {
        var catalog = new[]
        {
            new ThemeManifest("Forest", "Ada", ThemeMode.Dark, "d.axaml"),
            new ThemeManifest("Forest", "Ada", ThemeMode.Light, "l.axaml"),
            new ThemeManifest("Dawn", "Ada", ThemeMode.Light, "dawn.axaml")
        };

        Assert.Equal(new[] { ThemeMode.Dark, ThemeMode.Light }, ThemeSelection.AvailableModes("default", catalog));
        Assert.Equal(new[] { ThemeMode.Dark, ThemeMode.Light }, ThemeSelection.AvailableModes("Forest", catalog));
        Assert.Equal(new[] { ThemeMode.Light }, ThemeSelection.AvailableModes("Dawn", catalog));
        Assert.Empty(ThemeSelection.AvailableModes("Missing", catalog));
    }

    /// <summary>
    /// The dark file defines sections 1 to 4. The light file defines sections 1 and 2.
    /// </summary>
    [Fact]
    public void Theme_files_define_the_section_keys()
    {
        var root = FindRepositoryRoot();
        var dark = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Themes", "DarkTheme.axaml"));
        var light = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Themes", "LightTheme.axaml"));
        var section12 = ThemeKeys.Take(15).ToArray();

        foreach (var key in ThemeKeys)
            Assert.Contains("x:Key=\"" + key + "\"", dark, StringComparison.Ordinal);

        foreach (var key in section12)
            Assert.Contains("x:Key=\"" + key + "\"", light, StringComparison.Ordinal);
    }

    private static string Theme(string name, string mode, string author) =>
        $"""
        <x:String x:Key="ThemeName">{name}</x:String>
        <x:String x:Key="ThemeAuthor">{author}</x:String>
        <x:String x:Key="ThemeMode">{mode}</x:String>
        """;

    private static readonly string[] ThemeKeys =
    [
        "ThemeName", "ThemeAuthor", "ThemeMode",
        "Palette_Primary", "Palette_OnPrimary", "Palette_Background", "Palette_Surface", "Palette_Hover",
        "Palette_Border", "Palette_TextStrong", "Palette_TextSoft", "Palette_TextFaint", "Palette_Danger",
        "Palette_MissingBackground", "Palette_MissingForeground",
        "AppBackground", "AudienceBackground", "SettingsPageBackground", "PanelBackground", "ItemBackground", "HoverBackground", "Primary", "OnPrimary",
        "TextPrimary", "TextSecondary", "TextMuted", "BorderColor", "Danger", "MissingBackground",
        "MissingForeground", "DisplayInfoBackground", "PrimaryColor", "OnPrimaryColor", "TextSecondaryColor",
        "Size_PlayerControl", "Size_LargeButton", "Size_MiniButton", "Size_PillButton_Height", "Size_PlayIcon",
        "Size_Icon", "Size_TitleBar_Height", "Size_TitleChrome", "Size_TitleChromeIcon", "Size_Sidebar_Width",
        "Radius_Small", "Radius_Control", "Radius_Card", "Radius_Pill", "Spacing_Panel",
        "FontSize_Title", "FontSize_Body", "FontSize_Caption"
    ];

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

    private sealed class ListLog : ILoggingService
    {
        public List<string> Lines { get; } = new();

        public void Log(string message) => Lines.Add(message);
    }
}
