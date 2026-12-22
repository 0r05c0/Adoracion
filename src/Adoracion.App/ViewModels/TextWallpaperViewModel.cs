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
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One color cell. <see cref="Selected"/> follows the color the page is editing.
/// </summary>
public partial class SwatchOption : ObservableObject
{
    /// <summary>
    /// Creates a cell for <paramref name="color"/>.
    /// </summary>
    /// <param name="color">A hex color.</param>
    public SwatchOption(string color)
    {
        Color = color;
    }

    /// <summary>Gets the hex color.</summary>
    public string Color { get; }

    /// <summary>Gets or sets whether this cell is the current color.</summary>
    [ObservableProperty]
    private bool _selected;
}

/// <summary>
/// Checks a #RGB, #RRGGBB, or #AARRGGBB color.
/// </summary>
public static class HexColor
{
    /// <summary>
    /// Returns whether <paramref name="value"/> is a hex color the audience can store.
    /// </summary>
    /// <param name="value">The color text.</param>
    /// <returns>True for #RGB, #RRGGBB, and #AARRGGBB.</returns>
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] != '#')
            return false;
        if (value.Length is not (4 or 7 or 9))
            return false;

        for (var i = 1; i < value.Length; i++)
        {
            var c = value[i];
            var hex = c is >= '0' and <= '9' || c is >= 'a' and <= 'f' || c is >= 'A' and <= 'F';
            if (!hex)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Returns a stored hex color. A missing hash is accepted when the rest is hex.
    /// </summary>
    /// <param name="value">The color text.</param>
    /// <returns>The color with a leading hash, or null when the text is not a color.</returns>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var text = value.Trim();
        if (text[0] != '#')
            text = "#" + text;

        return IsValid(text) ? text : null;
    }
}

/// <summary>
/// Editors for the audience text and background. The text page and the wallpaper page share this draft.
/// A position, color, toggle, or slider is stored when it changes. The overlay sentence waits for save, as it did in v1.
/// </summary>
public partial class TextWallpaperViewModel : ObservableObject, IDisposable
{
    /// <summary>Gets the overlay positions the page offers. The nine cells match the v1 monitor grid.</summary>
    public static IReadOnlyList<string> PositionNames { get; } =
    [
        "TopLeft",
        "TopCenter",
        "TopRight",
        "CenterLeft",
        "Center",
        "CenterRight",
        "BottomLeft",
        "BottomCenter",
        "BottomRight"
    ];

    private readonly ISettingsStore _settings;
    private readonly Translations? _translations;
    private readonly Func<Task<string?>>? _pickImage;
    private readonly LanguageWatch _languageWatch;
    private bool _loading = true;
    private string _textColor = AudienceAppearance.DefaultTextColor;
    private string _shadowColor = AudienceAppearance.DefaultShadowColor;

    /// <summary>
    /// Creates the page and loads the appearance keys.
    /// </summary>
    /// <param name="settings">The settings store the audience window reads.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    /// <param name="pickImage">Opens the image picker. Tests omit it.</param>
    public TextWallpaperViewModel(ISettingsStore settings, Translations? translations = null, Func<Task<string?>>? pickImage = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _translations = translations;
        _pickImage = pickImage;
        TextSwatches = Palette.Select(color => new SwatchOption(color)).ToArray();
        ShadowSwatches = Palette.Select(color => new SwatchOption(color)).ToArray();
        Load();
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the text page title.</summary>
    public string Title => Phrase("Section_Text_Title", "Text");

    /// <summary>Gets the text page description.</summary>
    public string Description => Phrase("Section_Text_Description", "Customize the overlay text.");

    /// <summary>Gets the wallpaper page title.</summary>
    public string WallpaperTitle => Phrase("Section_Wallpaper_Title", "Wallpaper");

    /// <summary>Gets the wallpaper page description.</summary>
    public string WallpaperDescription => Phrase("Section_Wallpaper_Description", "Customize the background image.");

    /// <summary>Gets the overlay-text label.</summary>
    public string TextLabel => Phrase("Label_OverlayText", "Overlay Welcome Text");

    /// <summary>Gets the overlay-text description.</summary>
    public string TextDescription => Phrase("Settings_Appearance_OverlayTextDesc", "Enter the text to display on the media screen when idle.");

    /// <summary>Gets the position label.</summary>
    public string PositionLabel => Phrase("Label_OverlayPosition", "Overlay Position");

    /// <summary>Gets the font-size label.</summary>
    public string FontSizeLabel => Phrase("Label_FontSize", "Font Size");

    /// <summary>Gets the text-opacity label.</summary>
    public string TextAlphaLabel => Phrase("Label_TextAlpha", "Text Opacity");

    /// <summary>Gets the text-color label.</summary>
    public string TextColorLabel => Phrase("Label_TextColor", "Text Color");

    /// <summary>Gets the shadow toggle label.</summary>
    public string ShadowLabel => Phrase("Checkbox_EnableTextShadow", "Enable Text Shadow");

    /// <summary>Gets the shadow toggle description.</summary>
    public string ShadowDescription => Phrase("Settings_Appearance_TextShadowDesc", "Add depth and legibility behind overlay text.");

    /// <summary>Gets the shadow-color label.</summary>
    public string ShadowColorLabel => Phrase("Label_ShadowColor", "Shadow Color");

    /// <summary>Gets the shadow-blur label.</summary>
    public string ShadowBlurLabel => Phrase("Label_ShadowBlur", "Shadow Blur");

    /// <summary>Gets the shadow-depth label.</summary>
    public string ShadowDepthLabel => Phrase("Label_ShadowDepth", "Shadow Depth");

    /// <summary>Gets the shadow-opacity label.</summary>
    public string ShadowOpacityLabel => Phrase("Label_ShadowOpacity", "Shadow Opacity");

    /// <summary>Gets the background toggle label.</summary>
    public string BackgroundLabel => Phrase("Checkbox_EnableBackgroundImage", "Enable Background Image");

    /// <summary>Gets the background-path label.</summary>
    public string BackgroundPathLabel => Phrase("Label_BackgroundImage", "Background Image");

    /// <summary>Gets the background-image description.</summary>
    public string BackgroundDescription => Phrase("Settings_Appearance_BackgroundImageDesc", "Select an image to display as background when idle.");

    /// <summary>Gets the browse-button text.</summary>
    public string BrowseText => Phrase("Button_BrowseImage", "Browse Image");

    /// <summary>Gets the text-border label.</summary>
    public string BorderLabel => Phrase("Checkbox_EnableTextBorder", "Enable text border");

    /// <summary>Gets the text-border description.</summary>
    public string BorderDescription => Phrase("Settings_Appearance_TextBorderDesc", "Add an outline stroke around the overlay text.");

    /// <summary>Gets the on label shown beside a toggle.</summary>
    public string OnText => Phrase("Label_On", "On");

    /// <summary>Gets the off label shown beside a toggle.</summary>
    public string OffText => Phrase("Label_Off", "Off");

    /// <summary>Gets the save-button text.</summary>
    public string SaveText => Phrase("Button_Save", "Save");

    /// <summary>Gets the cancel-button text.</summary>
    public string CancelText => Phrase("Button_Cancel", "Cancel");

    /// <summary>Gets the overlay positions.</summary>
    public IReadOnlyList<string> Positions => PositionNames;

    /// <summary>Gets the swatch colors offered for text and shadow.</summary>
    public static IReadOnlyList<string> Palette { get; } =
    [
        "#FFFFFF",
        "#000000",
        "#808080",
        "#FF0000",
        "#0000FF",
        "#008000",
        "#FFFF00",
        "#FFA500",
        "#800080",
        "#008080",
        "#FFC0CB",
        "#A52A2A"
    ];

    /// <summary>Gets the text-color cells.</summary>
    public IReadOnlyList<SwatchOption> TextSwatches { get; }

    /// <summary>Gets the shadow-color cells.</summary>
    public IReadOnlyList<SwatchOption> ShadowSwatches { get; }

    /// <summary>Gets or sets the overlay text. An empty stored value shows the fallback verse.</summary>
    [ObservableProperty]
    private string _text = string.Empty;

    /// <summary>Gets or sets the overlay position.</summary>
    [ObservableProperty]
    private string _position = AudienceAppearance.DefaultPosition;

    /// <summary>Gets or sets the font size.</summary>
    [ObservableProperty]
    private double _fontSize = AudienceAppearance.DefaultFontSize;

    /// <summary>Gets or sets the text opacity.</summary>
    [ObservableProperty]
    private double _textAlpha = AudienceAppearance.DefaultTextAlpha;

    /// <summary>Gets or sets whether the text shadow is on.</summary>
    [ObservableProperty]
    private bool _shadow = true;

    /// <summary>Gets or sets the shadow blur.</summary>
    [ObservableProperty]
    private double _shadowBlur = AudienceAppearance.DefaultShadowBlur;

    /// <summary>Gets or sets the shadow depth.</summary>
    [ObservableProperty]
    private double _shadowDepth = AudienceAppearance.DefaultShadowDepth;

    /// <summary>Gets or sets the shadow opacity.</summary>
    [ObservableProperty]
    private double _shadowOpacity = AudienceAppearance.DefaultShadowOpacity;

    /// <summary>Gets or sets whether the background image is on.</summary>
    [ObservableProperty]
    private bool _backgroundEnabled = true;

    /// <summary>Gets or sets the background image path.</summary>
    [ObservableProperty]
    private string _backgroundPath = string.Empty;

    /// <summary>Gets or sets whether the text border is on.</summary>
    [ObservableProperty]
    private bool _border;

    /// <summary>Gets or sets the text color. A value that is not hex is ignored.</summary>
    public string TextColor
    {
        get => _textColor;
        set
        {
            var color = HexColor.Normalize(value);
            if (color is null)
                return;

            if (SetProperty(ref _textColor, color))
            {
                Mark(TextSwatches, color);
                Persist(SettingKeys.OverlayTextColor, color);
            }
        }
    }

    /// <summary>Gets or sets the shadow color. A value that is not hex is ignored.</summary>
    public string ShadowColor
    {
        get => _shadowColor;
        set
        {
            var color = HexColor.Normalize(value);
            if (color is null)
                return;

            if (SetProperty(ref _shadowColor, color))
            {
                Mark(ShadowSwatches, color);
                Persist(SettingKeys.OverlayShadowColor, color);
            }
        }
    }

    partial void OnPositionChanged(string value)
    {
        if (PositionNames.Contains(value))
            Persist(SettingKeys.OverlayPosition, value);
    }

    partial void OnFontSizeChanged(double value) => Persist(SettingKeys.OverlayFontSize, Number(value));

    partial void OnTextAlphaChanged(double value) => Persist(SettingKeys.OverlayTextAlpha, Number(value));

    partial void OnShadowChanged(bool value) => Persist(SettingKeys.EnableTextShadow, Flag(value));

    partial void OnShadowBlurChanged(double value) => Persist(SettingKeys.OverlayShadowBlur, Number(value));

    partial void OnShadowDepthChanged(double value) => Persist(SettingKeys.OverlayShadowDepth, Number(value));

    partial void OnShadowOpacityChanged(double value) => Persist(SettingKeys.OverlayShadowOpacity, Number(value));

    partial void OnBackgroundEnabledChanged(bool value) => Persist(SettingKeys.EnableBackgroundImage, Flag(value));

    partial void OnBackgroundPathChanged(string value) => Persist(SettingKeys.BackgroundImagePath, value ?? string.Empty);

    partial void OnBorderChanged(bool value) => Persist(SettingKeys.EnableTextBorder, Flag(value));

    /// <summary>
    /// Writes every appearance key. Numbers use the invariant culture.
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        _settings.SetSetting(SettingKeys.OverlayText, Text);
        _settings.SetSetting(SettingKeys.OverlayPosition, string.IsNullOrWhiteSpace(Position) ? AudienceAppearance.DefaultPosition : Position);
        _settings.SetSetting(SettingKeys.OverlayFontSize, Number(FontSize));
        _settings.SetSetting(SettingKeys.OverlayTextAlpha, Number(TextAlpha));
        _settings.SetSetting(SettingKeys.OverlayTextColor, TextColor);
        _settings.SetSetting(SettingKeys.EnableTextShadow, Flag(Shadow));
        _settings.SetSetting(SettingKeys.OverlayShadowColor, ShadowColor);
        _settings.SetSetting(SettingKeys.OverlayShadowBlur, Number(ShadowBlur));
        _settings.SetSetting(SettingKeys.OverlayShadowDepth, Number(ShadowDepth));
        _settings.SetSetting(SettingKeys.OverlayShadowOpacity, Number(ShadowOpacity));
        _settings.SetSetting(SettingKeys.EnableBackgroundImage, Flag(BackgroundEnabled));
        _settings.SetSetting(SettingKeys.BackgroundImagePath, BackgroundPath ?? string.Empty);
        _settings.SetSetting(SettingKeys.EnableTextBorder, Flag(Border));
    }

    /// <summary>
    /// Reloads the stored values and drops the overlay-text draft.
    /// </summary>
    [RelayCommand]
    private void Cancel() => Load();

    /// <summary>
    /// Opens the image picker and stores the chosen path.
    /// </summary>
    [RelayCommand]
    private async Task Browse()
    {
        if (_pickImage is null)
            return;

        var path = await _pickImage();
        if (string.IsNullOrWhiteSpace(path))
            return;

        BackgroundPath = path;
    }

    /// <summary>
    /// Selects an overlay position from the monitor grid.
    /// </summary>
    /// <param name="position">One of <see cref="PositionNames"/>.</param>
    [RelayCommand]
    private void ChoosePosition(string? position)
    {
        if (position is not null && PositionNames.Contains(position))
            Position = position;
    }

    /// <summary>
    /// Selects a text color from a swatch.
    /// </summary>
    /// <param name="color">A hex color.</param>
    [RelayCommand]
    private void ChooseTextColor(string? color)
    {
        if (HexColor.Normalize(color) is not null)
            TextColor = color!;
    }

    /// <summary>
    /// Selects a shadow color from a swatch.
    /// </summary>
    /// <param name="color">A hex color.</param>
    [RelayCommand]
    private void ChooseShadowColor(string? color)
    {
        if (HexColor.Normalize(color) is not null)
            ShadowColor = color!;
    }

    private void Load()
    {
        _loading = true;
        var text = _settings.GetSetting(SettingKeys.OverlayText, string.Empty);
        Text = string.IsNullOrWhiteSpace(text) ? AudienceAppearance.FallbackText : text;
        Position = _settings.GetSetting(SettingKeys.OverlayPosition, AudienceAppearance.DefaultPosition);
        FontSize = Number(SettingKeys.OverlayFontSize, AudienceAppearance.DefaultFontSize);
        TextAlpha = Number(SettingKeys.OverlayTextAlpha, AudienceAppearance.DefaultTextAlpha);
        TextColor = Color(SettingKeys.OverlayTextColor, AudienceAppearance.DefaultTextColor);
        Shadow = Flag(SettingKeys.EnableTextShadow, true);
        ShadowColor = Color(SettingKeys.OverlayShadowColor, AudienceAppearance.DefaultShadowColor);
        ShadowBlur = Number(SettingKeys.OverlayShadowBlur, AudienceAppearance.DefaultShadowBlur);
        ShadowDepth = Number(SettingKeys.OverlayShadowDepth, AudienceAppearance.DefaultShadowDepth);
        ShadowOpacity = Number(SettingKeys.OverlayShadowOpacity, AudienceAppearance.DefaultShadowOpacity);
        BackgroundEnabled = Flag(SettingKeys.EnableBackgroundImage, true);
        BackgroundPath = _settings.GetSetting(SettingKeys.BackgroundImagePath, string.Empty);
        Border = Flag(SettingKeys.EnableTextBorder, false);
        Mark(TextSwatches, TextColor);
        Mark(ShadowSwatches, ShadowColor);
        _loading = false;
    }

    private void Persist(string key, string value)
    {
        if (_loading)
            return;

        _settings.SetSetting(key, value);
    }

    private static void Mark(IReadOnlyList<SwatchOption>? swatches, string color)
    {
        if (swatches is null)
            return;

        foreach (var swatch in swatches)
            swatch.Selected = string.Equals(swatch.Color, color, StringComparison.OrdinalIgnoreCase);
    }

    private double Number(string key, double fallback)
    {
        var text = _settings.GetSetting(key, fallback.ToString(CultureInfo.InvariantCulture));
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }

    private string Color(string key, string fallback)
    {
        var text = _settings.GetSetting(key, fallback);
        return HexColor.Normalize(text) ?? fallback;
    }

    private bool Flag(string key, bool fallback)
    {
        var text = _settings.GetSetting(key, fallback ? "True" : "False");
        return bool.TryParse(text, out var value) ? value : fallback;
    }

    private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "True" : "False";

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(WallpaperTitle));
        OnPropertyChanged(nameof(WallpaperDescription));
        OnPropertyChanged(nameof(TextLabel));
        OnPropertyChanged(nameof(TextDescription));
        OnPropertyChanged(nameof(PositionLabel));
        OnPropertyChanged(nameof(FontSizeLabel));
        OnPropertyChanged(nameof(TextAlphaLabel));
        OnPropertyChanged(nameof(TextColorLabel));
        OnPropertyChanged(nameof(ShadowLabel));
        OnPropertyChanged(nameof(ShadowDescription));
        OnPropertyChanged(nameof(ShadowColorLabel));
        OnPropertyChanged(nameof(ShadowBlurLabel));
        OnPropertyChanged(nameof(ShadowDepthLabel));
        OnPropertyChanged(nameof(ShadowOpacityLabel));
        OnPropertyChanged(nameof(BackgroundLabel));
        OnPropertyChanged(nameof(BackgroundPathLabel));
        OnPropertyChanged(nameof(BackgroundDescription));
        OnPropertyChanged(nameof(BrowseText));
        OnPropertyChanged(nameof(BorderLabel));
        OnPropertyChanged(nameof(BorderDescription));
        OnPropertyChanged(nameof(OnText));
        OnPropertyChanged(nameof(OffText));
        OnPropertyChanged(nameof(SaveText));
        OnPropertyChanged(nameof(CancelText));
    }

    private string Phrase(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;
}
