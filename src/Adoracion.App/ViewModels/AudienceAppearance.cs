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

using System.Globalization;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Appearance values for the audience overlay. A bad number falls back to the WPF default.
/// </summary>
public sealed class AudienceAppearance
{
    /// <summary>
    /// Gets the verse used when the overlay text setting is empty.
    /// </summary>
    public const string FallbackText = "Let everything that has breath praise the Lord. Praise the Lord!";

    /// <summary>
    /// Gets the default overlay position.
    /// </summary>
    public const string DefaultPosition = "BottomLeft";

    /// <summary>
    /// Gets the default font size.
    /// </summary>
    public const double DefaultFontSize = 45;

    /// <summary>
    /// Gets the default text alpha.
    /// </summary>
    public const double DefaultTextAlpha = 100;

    /// <summary>
    /// Gets the default text color.
    /// </summary>
    public const string DefaultTextColor = "#FFFFFF";

    /// <summary>
    /// Gets the default shadow color.
    /// </summary>
    public const string DefaultShadowColor = "#000000";

    /// <summary>
    /// Gets the default shadow blur.
    /// </summary>
    public const double DefaultShadowBlur = 20;

    /// <summary>
    /// Gets the default shadow depth.
    /// </summary>
    public const double DefaultShadowDepth = 0;

    /// <summary>
    /// Gets the default shadow opacity.
    /// </summary>
    public const double DefaultShadowOpacity = 80;

    private AudienceAppearance(
        string position,
        string text,
        double fontSize,
        double textAlpha,
        string textColor,
        bool shadow,
        string shadowColor,
        double shadowBlur,
        double shadowDepth,
        double shadowOpacity,
        bool backgroundEnabled,
        string backgroundPath,
        bool border)
    {
        Position = position;
        Text = text;
        FontSize = fontSize;
        TextAlpha = textAlpha;
        TextColor = textColor;
        Shadow = shadow;
        ShadowColor = shadowColor;
        ShadowBlur = shadowBlur;
        ShadowDepth = shadowDepth;
        ShadowOpacity = shadowOpacity;
        BackgroundEnabled = backgroundEnabled;
        BackgroundPath = backgroundPath;
        Border = border;
    }

    /// <summary>Gets the text position.</summary>
    public string Position { get; }

    /// <summary>Gets the overlay text, or the fallback verse when the setting is empty.</summary>
    public string Text { get; }

    /// <summary>Gets the font size.</summary>
    public double FontSize { get; }

    /// <summary>Gets the text alpha.</summary>
    public double TextAlpha { get; }

    /// <summary>Gets the text color.</summary>
    public string TextColor { get; }

    /// <summary>Gets a value indicating whether the text shadow is on.</summary>
    public bool Shadow { get; }

    /// <summary>Gets the shadow color.</summary>
    public string ShadowColor { get; }

    /// <summary>Gets the shadow blur.</summary>
    public double ShadowBlur { get; }

    /// <summary>Gets the shadow depth.</summary>
    public double ShadowDepth { get; }

    /// <summary>Gets the shadow opacity.</summary>
    public double ShadowOpacity { get; }

    /// <summary>Gets a value indicating whether the background image is enabled.</summary>
    public bool BackgroundEnabled { get; }

    /// <summary>Gets the background image path.</summary>
    public string BackgroundPath { get; }

    /// <summary>Gets a value indicating whether the text border is on.</summary>
    public bool Border { get; }

    /// <summary>
    /// Reads the appearance keys. Invalid numbers use the defaults.
    /// </summary>
    /// <param name="store">The settings store.</param>
    /// <returns>The appearance.</returns>
    public static AudienceAppearance Read(ISettingsStore store)
    {
        var text = store.GetSetting(SettingKeys.OverlayText, FallbackText);
        if (string.IsNullOrWhiteSpace(text))
            text = FallbackText;

        return new AudienceAppearance(
            store.GetSetting(SettingKeys.OverlayPosition, DefaultPosition),
            text,
            Number(store, SettingKeys.OverlayFontSize, DefaultFontSize),
            Number(store, SettingKeys.OverlayTextAlpha, DefaultTextAlpha),
            store.GetSetting(SettingKeys.OverlayTextColor, DefaultTextColor),
            Flag(store, SettingKeys.EnableTextShadow, true),
            store.GetSetting(SettingKeys.OverlayShadowColor, DefaultShadowColor),
            Number(store, SettingKeys.OverlayShadowBlur, DefaultShadowBlur),
            Number(store, SettingKeys.OverlayShadowDepth, DefaultShadowDepth),
            Number(store, SettingKeys.OverlayShadowOpacity, DefaultShadowOpacity),
            Flag(store, SettingKeys.EnableBackgroundImage, true),
            store.GetSetting(SettingKeys.BackgroundImagePath, string.Empty),
            Flag(store, SettingKeys.EnableTextBorder, false));
    }

    /// <summary>
    /// Returns whether <paramref name="key"/> changes the audience text or the idle background.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>True for an appearance key.</returns>
    public static bool IsAppearanceKey(string? key) => key is
        SettingKeys.OverlayPosition
        or SettingKeys.OverlayText
        or SettingKeys.OverlayFontSize
        or SettingKeys.OverlayTextAlpha
        or SettingKeys.OverlayTextColor
        or SettingKeys.EnableTextShadow
        or SettingKeys.OverlayShadowColor
        or SettingKeys.OverlayShadowBlur
        or SettingKeys.OverlayShadowDepth
        or SettingKeys.OverlayShadowOpacity
        or SettingKeys.EnableBackgroundImage
        or SettingKeys.BackgroundImagePath
        or SettingKeys.EnableTextBorder;

    private static double Number(ISettingsStore store, string key, double fallback)
    {
        var text = store.GetSetting(key, fallback.ToString(CultureInfo.InvariantCulture));
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }

    private static bool Flag(ISettingsStore store, string key, bool fallback)
    {
        var text = store.GetSetting(key, fallback ? "True" : "False");
        return bool.TryParse(text, out var value) ? value : fallback;
    }
}
