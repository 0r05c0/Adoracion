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
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;

namespace Adoracion.UITests;

/// <summary>
/// The dark theme exposes the keys story 27a requires, and startup keeps the native splash until the operator window is up.
/// </summary>
public class SplashThemeTests
{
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

    private static readonly string[] IconKeys =
    [
        "AppIcon", "DesktopWindowsIcon", "ExpandMoreIcon", "MonitorIcon", "LayoutIcon", "SettingsIcon",
        "MinimizeIcon", "MaximizeIcon", "CloseIcon", "SkipPreviousIcon", "PlayArrowIcon", "StopIcon",
        "SkipNextIcon", "VolumeDownIcon", "VolumeUpIcon", "VolumeMuteIcon", "PauseIcon", "FolderIcon",
        "LanguageIcon", "PaletteIcon", "InfoIcon", "DeleteIcon", "AddIcon", "LightModeIcon", "DarkModeIcon",
        "SearchIcon", "SaveIcon", "UpdateIcon", "FolderOpenIcon", "MusicNoteIcon", "StarFilledIcon",
        "StarOutlineIcon", "USBIcon", "ImageIcon", "QuestionMarkIcon", "ClapperboardIcon",
        "ContrastIcon", "PictureInPictureIcon", "ReturnArrowIcon", "ShuffleIcon", "LoadingIcon", "RemoteIcon"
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
    /// The native splash stays up until a posted step shows the operator window.
    /// </summary>
    [Fact]
    public void Native_splash_stays_until_the_operator_window()
    {
        var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "Adoracion.App", "App.axaml.cs"));
        var settings = source.IndexOf("ReportStage(SplashStartup.Settings)", StringComparison.Ordinal);
        var theme = source.IndexOf("ReportStage(SplashStartup.Theme)", StringComparison.Ordinal);
        var ui = source.IndexOf("ReportStage(SplashStartup.Interface)", StringComparison.Ordinal);
        var post = source.IndexOf("Dispatcher.UIThread.Post(BuildOperatorShell, DispatcherPriority.Background)", StringComparison.Ordinal);
        var media = source.IndexOf("ReportStage(SplashStartup.Media)", StringComparison.Ordinal);
        var visualizer = source.IndexOf("ReportStage(SplashStartup.Visualizer)", StringComparison.Ordinal);
        var showMain = source.IndexOf("mainWindow.Show()", StringComparison.Ordinal);
        var close = source.IndexOf("EarlySplash.Close()", StringComparison.Ordinal);
        var release = source.LastIndexOf("ShutdownMode.OnLastWindowClose", StringComparison.Ordinal);
        Assert.True(settings >= 0 && theme > settings && ui > theme && post > ui && media > post && visualizer > media && showMain > visualizer && close > showMain && release > close);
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
