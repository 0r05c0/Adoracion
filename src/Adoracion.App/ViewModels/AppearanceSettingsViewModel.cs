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
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;
using Adoracion.Core.Themes;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One row in the custom-theme dropdown. The built-in row has no author.
/// </summary>
public sealed class ThemeOption
{
    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="name">The theme name stored in settings.</param>
    /// <param name="author">The author, empty for the built-in theme.</param>
    public ThemeOption(string name, string label, string author)
    {
        Name = name;
        Label = label;
        Author = author;
    }

    /// <summary>Gets the theme name stored in settings.</summary>
    public string Name { get; }

    /// <summary>Gets the dropdown text.</summary>
    public string Label { get; }

    /// <summary>Gets the author line.</summary>
    public string Author { get; }

    /// <summary>Gets whether the author line is shown.</summary>
    public bool ShowAuthor => Author.Length > 0;
}

/// <summary>
/// Theme mode cards and the custom-theme list. A choice applies at once and is saved only when that succeeds.
/// </summary>
public partial class AppearanceSettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Gets the stored name of the built-in theme.</summary>
    public const string DefaultName = "default";

    private readonly ISettingsStore _settings;
    private readonly IThemeApplier _applier;
    private readonly IFileReveal _reveal;
    private readonly string _themesFolder;
    private readonly Func<IReadOnlyList<ThemeManifest>> _discover;
    private readonly Translations? _translations;
    private readonly LanguageWatch _languageWatch;
    private IReadOnlyList<ThemeManifest> _catalog = [];
    private ThemeMode _mode = ThemeMode.Dark;
    private string _appliedName = DefaultName;
    private ThemeMode _appliedMode = ThemeMode.Dark;
    private bool _loading = true;

    /// <summary>
    /// Creates the page and shows the saved theme without applying it again.
    /// </summary>
    /// <param name="settings">Stores the theme name and mode.</param>
    /// <param name="applier">Applies a choice at once.</param>
    /// <param name="reveal">Opens the themes folder.</param>
    /// <param name="themesFolder">The user themes folder. It is created when the operator opens it.</param>
    /// <param name="discover">Lists themes. Called again by refresh.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    public AppearanceSettingsViewModel(
        ISettingsStore settings,
        IThemeApplier applier,
        IFileReveal reveal,
        string themesFolder,
        Func<IReadOnlyList<ThemeManifest>> discover,
        Translations? translations = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _applier = applier ?? throw new ArgumentNullException(nameof(applier));
        _reveal = reveal ?? throw new ArgumentNullException(nameof(reveal));
        _themesFolder = themesFolder ?? throw new ArgumentNullException(nameof(themesFolder));
        _discover = discover ?? throw new ArgumentNullException(nameof(discover));
        _translations = translations;
        Themes = new ObservableCollection<ThemeOption>();
        _catalog = _discover();
        var savedName = _settings.GetSetting(SettingKeys.ThemeName, DefaultName);
        _mode = ThemeModes.Parse(_settings.GetSetting(SettingKeys.ThemeMode, nameof(ThemeMode.Dark)));
        Show(savedName, _mode);
        _appliedName = SelectedTheme?.Name ?? DefaultName;
        _appliedMode = _mode;
        _loading = false;
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Phrase("Section_Appearance_Title", "Theme Appearance");

    /// <summary>Gets the page description.</summary>
    public string Description => Phrase("Section_Appearance_Description", "Customize how Adoracion looks.");

    /// <summary>Gets the light-mode card text.</summary>
    public string LightText => Phrase("Label_LightMode", "Light Mode");

    /// <summary>Gets the dark-mode card text.</summary>
    public string DarkText => Phrase("Label_DarkMode", "Dark Mode");

    /// <summary>Gets the custom-theme label.</summary>
    public string CustomThemeLabel => Phrase("Label_CustomTheme", "Custom Accent Theme");

    /// <summary>Gets the open-folder button text.</summary>
    public string OpenFolderText => Phrase("Button_OpenThemesFolder", "Open themes folder");

    /// <summary>Gets the current mode.</summary>
    public ThemeMode Mode => _mode;

    /// <summary>Gets whether the light card can be used for the selected theme.</summary>
    public bool LightEnabled => Offers(SelectedTheme?.Name ?? DefaultName, ThemeMode.Light);

    /// <summary>Gets whether the dark card can be used for the selected theme.</summary>
    public bool DarkEnabled => Offers(SelectedTheme?.Name ?? DefaultName, ThemeMode.Dark);

    /// <summary>Gets whether the light card is the current mode.</summary>
    public bool LightSelected => _mode == ThemeMode.Light;

    /// <summary>Gets whether the dark card is the current mode.</summary>
    public bool DarkSelected => _mode == ThemeMode.Dark;

    /// <summary>Gets the dropdown rows. The first row is the built-in theme.</summary>
    public ObservableCollection<ThemeOption> Themes { get; }

    /// <summary>Gets or sets the theme row. A change applies at once.</summary>
    [ObservableProperty]
    private ThemeOption? _selectedTheme;

    /// <summary>
    /// Switches to light. A theme that has no light file returns the dropdown to the built-in theme.
    /// </summary>
    [RelayCommand]
    private void ChooseLight() => Commit(SelectedTheme?.Name ?? DefaultName, ThemeMode.Light);

    /// <summary>
    /// Switches to dark. A theme that has no dark file returns the dropdown to the built-in theme.
    /// </summary>
    [RelayCommand]
    private void ChooseDark() => Commit(SelectedTheme?.Name ?? DefaultName, ThemeMode.Dark);

    /// <summary>
    /// Creates the themes folder when it is missing and asks the file manager to show it.
    /// </summary>
    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(_themesFolder);
        _reveal.Reveal(_themesFolder);
    }

    /// <summary>
    /// Reads the themes folder again so a theme copied in while the page is open appears.
    /// </summary>
    [RelayCommand]
    private void Refresh()
    {
        _catalog = _discover();
        Show(SelectedTheme?.Name ?? DefaultName, _mode);
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (_loading || value is null)
            return;

        Commit(value.Name, _mode);
    }

    private void Commit(string name, ThemeMode mode)
    {
        var previousName = _appliedName;
        var previousMode = _appliedMode;
        var nextName = Offers(name, mode) ? name : DefaultName;
        var choice = ThemeSelection.Resolve(nextName, mode.ToString(), _catalog);
        if (!_applier.Apply(choice).Applied)
        {
            Show(previousName, previousMode);
            return;
        }

        var stored = string.Equals(nextName, DefaultName, StringComparison.OrdinalIgnoreCase)
            ? DefaultName
            : _catalog.First(item => string.Equals(item.Name, nextName, StringComparison.OrdinalIgnoreCase)).Name;
        _settings.SetSetting(SettingKeys.ThemeName, stored);
        _settings.SetSetting(SettingKeys.ThemeMode, mode.ToString());
        _appliedName = stored;
        _appliedMode = mode;
        Show(stored, mode);
    }

    private void Show(string name, ThemeMode mode)
    {
        _loading = true;
        _mode = mode;
        Themes.Clear();
        Themes.Add(new ThemeOption(DefaultName, Phrase("Theme_Standard", DefaultName), string.Empty));
        foreach (var item in _catalog)
        {
            if (item.Mode != mode || string.Equals(item.Name, DefaultName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (Themes.Any(option => string.Equals(option.Name, item.Name, StringComparison.OrdinalIgnoreCase)))
                continue;

            Themes.Add(new ThemeOption(item.Name, item.Name, item.Author));
        }

        SelectedTheme = Themes.FirstOrDefault(option => string.Equals(option.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? Themes[0];
        _loading = false;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(LightEnabled));
        OnPropertyChanged(nameof(DarkEnabled));
        OnPropertyChanged(nameof(LightSelected));
        OnPropertyChanged(nameof(DarkSelected));
    }

    private bool Offers(string name, ThemeMode mode) =>
        ThemeSelection.AvailableModes(name, _catalog).Contains(mode);

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(LightText));
        OnPropertyChanged(nameof(DarkText));
        OnPropertyChanged(nameof(CustomThemeLabel));
        OnPropertyChanged(nameof(OpenFolderText));
        Show(SelectedTheme?.Name ?? _appliedName, _mode);
    }

    private string Phrase(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;
}
