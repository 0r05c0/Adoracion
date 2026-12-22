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

namespace Adoracion.Core.Settings;

/// <summary>
/// Keys stored by <see cref="ISettingsStore"/>.
/// </summary>
public static class SettingKeys
{
    /// <summary>
    /// Gets the language code key.
    /// </summary>
    public const string Language = "Language";

    /// <summary>
    /// Gets the logging enabled key.
    /// </summary>
    public const string Logging = "EnableLogging";

    /// <summary>
    /// Gets the crossfade enabled key.
    /// </summary>
    public const string Crossfade = "Crossfade";

    /// <summary>
    /// Gets how many milliseconds crossfade seeks into the new item when Next replaces a playing track.
    /// </summary>
    public const string CrossfadeForward = "CrossfadeForward";

    /// <summary>
    /// Gets the media engine key.
    /// </summary>
    public const string MediaEngine = "MediaEngine";

    /// <summary>
    /// Gets the theme name key.
    /// </summary>
    public const string ThemeName = "ThemeName";

    /// <summary>
    /// Gets the theme mode key.
    /// </summary>
    public const string ThemeMode = "ThemeMode";

    /// <summary>
    /// Gets the selected audience screen key.
    /// </summary>
    public const string SelectedScreen = "SelectedScreen";

    /// <summary>
    /// Gets the extra media-folder list key. The value is a JSON array of paths.
    /// </summary>
    public const string MediaFolders = "MediaFolders";

    /// <summary>
    /// Gets the hymns folder path. A missing value uses the default library from <c>HymnLibraryLocation</c>.
    /// </summary>
    public const string HymnsFolder = "HymnsFolder";

    /// <summary>
    /// Gets the overlay position key.
    /// </summary>
    public const string OverlayPosition = "OverlayPosition";

    /// <summary>
    /// Gets the overlay text key.
    /// </summary>
    public const string OverlayText = "OverlayText";

    /// <summary>
    /// Gets the overlay font size key.
    /// </summary>
    public const string OverlayFontSize = "OverlayFontSize";

    /// <summary>
    /// Gets the overlay text alpha key.
    /// </summary>
    public const string OverlayTextAlpha = "OverlayTextAlpha";

    /// <summary>
    /// Gets the overlay text color key.
    /// </summary>
    public const string OverlayTextColor = "OverlayTextColor";

    /// <summary>
    /// Gets the text shadow enabled key.
    /// </summary>
    public const string EnableTextShadow = "EnableTextShadow";

    /// <summary>
    /// Gets the overlay shadow color key.
    /// </summary>
    public const string OverlayShadowColor = "OverlayShadowColor";

    /// <summary>
    /// Gets the overlay shadow blur key.
    /// </summary>
    public const string OverlayShadowBlur = "OverlayShadowBlur";

    /// <summary>
    /// Gets the overlay shadow depth key.
    /// </summary>
    public const string OverlayShadowDepth = "OverlayShadowDepth";

    /// <summary>
    /// Gets the overlay shadow opacity key.
    /// </summary>
    public const string OverlayShadowOpacity = "OverlayShadowOpacity";

    /// <summary>
    /// Gets the background image enabled key.
    /// </summary>
    public const string EnableBackgroundImage = "EnableBackgroundImage";

    /// <summary>
    /// Gets the background image path key.
    /// </summary>
    public const string BackgroundImagePath = "BackgroundImagePath";

    /// <summary>
    /// Gets the text border enabled key.
    /// </summary>
    public const string EnableTextBorder = "EnableTextBorder";

    /// <summary>
    /// Gets the phone-remote switch. A fresh install is off, and the splash does not listen.
    /// </summary>
    public const string RemoteEnabled = "RemoteEnabled";

    /// <summary>
    /// Gets the phone-remote port. A missing value, or a value outside 1–65535, is 8765.
    /// </summary>
    public const string RemotePort = "RemotePort";

    /// <summary>
    /// Gets whether the phone remote advertises <c>adoracion-remote.local</c>. A missing value is on.
    /// </summary>
    public const string RemoteMdns = "RemoteMdns";

    /// <summary>
    /// Gets whether the phone remote creates a Wi-Fi access point when no Ethernet or Wi-Fi network is connected.
    /// </summary>
    public const string RemoteAccessPoint = "RemoteAccessPoint";

    /// <summary>
    /// Gets whether engine video output is capped at 720p. A machine under 5 GB ignores this and keeps the cap on.
    /// </summary>
    public const string CapVideo720 = "CapVideo720";

    /// <summary>
    /// Gets whether the operator miniature is shown. A missing value is on.
    /// </summary>
    public const string ShowMiniature = "ShowMiniature";
}
