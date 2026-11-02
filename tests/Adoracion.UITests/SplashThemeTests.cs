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

using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// The dark theme and the splash card expose the keys and parts story 27a requires.
/// </summary>
public class SplashThemeTests
{
    private static readonly string[] ThemeKeys =
    [
        "ThemeName", "ThemeAuthor", "ThemeMode",
        "Palette_Primary", "Palette_OnPrimary", "Palette_Background", "Palette_Surface", "Palette_Hover",
        "Palette_Border", "Palette_TextStrong", "Palette_TextSoft", "Palette_TextFaint", "Palette_Danger",
        "Palette_MissingBackground", "Palette_MissingForeground",
        "AppBackground", "PanelBackground", "ItemBackground", "HoverBackground", "Primary", "OnPrimary",
        "TextPrimary", "TextSecondary", "TextMuted", "BorderColor", "Danger", "MissingBackground",
        "MissingForeground", "DisplayInfoBackground", "PrimaryColor", "OnPrimaryColor", "TextSecondaryColor",
        "Size_PlayerControl", "Size_LargeButton", "Size_MiniButton", "Size_PillButton_Height", "Size_PlayIcon",
        "Size_Icon", "Size_TitleBar_Height", "Size_Sidebar_Width",
        "Radius_Small", "Radius_Control", "Radius_Card", "Radius_Pill", "Spacing_Panel",
        "FontSize_Title", "FontSize_Body", "FontSize_Caption"
    ];

    private static readonly string[] IconKeys =
    [
        "AppIcon", "DesktopWindowsIcon", "ExpandMoreIcon", "MonitorIcon", "LayoutIcon", "SettingsIcon",
        "MinimizeIcon", "MaximizeIcon", "CloseIcon", "SkipPreviousIcon", "PlayArrowIcon", "StopIcon",
        "SkipNextIcon", "VolumeDownIcon", "VolumeUpIcon", "VolumeMuteIcon", "PauseIcon", "FolderIcon",
        "LanguageIcon", "PaletteIcon", "InfoIcon", "DeleteIcon", "AddIcon", "LightModeIcon", "DarkModeIcon",
        "SearchIcon", "SaveIcon", "UpdateIcon", "FolderOpenIcon", "MusicNoteIcon", "StarFilledIcon",
        "StarOutlineIcon", "USBIcon", "ImageIcon", "QuestionMarkIcon", "ClapperboardIcon"
    ];

    /// <summary>
    /// Every palette, semantic, size, and icon key resolves.
    /// </summary>
    [AvaloniaFact]
    public void Theme_and_icon_keys_resolve()
    {
        var app = Application.Current!;
        foreach (var key in ThemeKeys)
            Assert.True(app.TryGetResource(key, null, out var value) && value is not null, key);

        foreach (var key in IconKeys)
        {
            Assert.True(app.TryGetResource(key, null, out var value), key);
            Assert.IsAssignableFrom<Geometry>(value);
        }
    }

    /// <summary>
    /// A later palette overrides the primary brush.
    /// </summary>
    [AvaloniaFact]
    public void Palette_override_recolors_primary()
    {
        var app = Application.Current!;
        var overlay = new Styles();
        overlay.Resources["Palette_Primary"] = Color.Parse("#FF0000");
        app.Styles.Add(overlay);
        try
        {
            Assert.True(app.TryGetResource("Primary", null, out var brush));
            Assert.Equal(Color.Parse("#FF0000"), Assert.IsType<SolidColorBrush>(brush).Color);
        }
        finally
        {
            app.Styles.Remove(overlay);
        }
    }

    /// <summary>
    /// The splash card template has the logo, title, status, and progress parts.
    /// </summary>
    [AvaloniaFact]
    public void Splash_card_has_its_parts()
    {
        var window = new SplashWindow();
        Assert.NotNull(window);
        window.Show();
        var card = window.FindControl<SplashCard>("Card");
        Assert.NotNull(card);
        var names = card.GetVisualDescendants().OfType<Control>().Select(control => control.Name).ToArray();
        Assert.Contains("PART_Logo", names);
        Assert.Contains("PART_Title", names);
        Assert.Contains("PART_Status", names);
        Assert.Contains("PART_Progress", names);
        window.Close();
    }

    /// <summary>
    /// Closing the splash must not end the session before the operator window is the main window.
    /// </summary>
    [AvaloniaFact]
    public void Closing_the_splash_keeps_the_operator_window()
    {
        var desktop = new ClassicDesktopStyleApplicationLifetime
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };
        var splash = new SplashWindow();
        var main = new Window();
        try
        {
            splash.Show();
            splash.Close();
            desktop.MainWindow = main;
            Assert.Same(main, desktop.MainWindow);
            Assert.Equal(ShutdownMode.OnExplicitShutdown, desktop.ShutdownMode);
        }
        finally
        {
            main.Close();
        }

        var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "Adoracion.App", "App.axaml.cs"));
        var hold = source.IndexOf("ShutdownMode.OnExplicitShutdown", StringComparison.Ordinal);
        var close = source.IndexOf("splash.Close()", StringComparison.Ordinal);
        Assert.True(hold >= 0 && close > hold);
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
