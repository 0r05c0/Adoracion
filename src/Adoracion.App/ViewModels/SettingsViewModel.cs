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
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Localization;

namespace Adoracion.App.ViewModels;

/// <summary>
/// The settings sidebar and the page it shows.
/// </summary>
public partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly Translations? _translations;
    private readonly GeneralSettingsViewModel? _general;
    private readonly FoldersSettingsViewModel? _folders;
    private readonly TextWallpaperViewModel? _text;
    private readonly ScreenSettingsViewModel? _screen;
    private readonly AppearanceSettingsViewModel? _appearance;
    private readonly AboutSettingsViewModel? _about;
    private readonly UpdatesSettingsViewModel? _updates;
    private readonly RemoteSettingsViewModel? _remote;
    private readonly LanguageWatch _languageWatch;

    /// <summary>
    /// Creates the ten pages and selects the first.
    /// </summary>
    /// <param name="translations">Page titles. Tests omit it and get the English fallbacks.</param>
    /// <param name="general">The language page.</param>
    /// <param name="folders">The media-folders page.</param>
    /// <param name="text">The text and wallpaper draft.</param>
    /// <param name="screen">The audience-screen page.</param>
    /// <param name="appearance">The theme page.</param>
    /// <param name="about">The about page.</param>
    /// <param name="updates">The updates page.</param>
    /// <param name="remote">The phone-remote page. Closing settings does not stop it.</param>
    public SettingsViewModel(
        Translations? translations = null,
        GeneralSettingsViewModel? general = null,
        FoldersSettingsViewModel? folders = null,
        TextWallpaperViewModel? text = null,
        ScreenSettingsViewModel? screen = null,
        AppearanceSettingsViewModel? appearance = null,
        AboutSettingsViewModel? about = null,
        UpdatesSettingsViewModel? updates = null,
        RemoteSettingsViewModel? remote = null)
    {
        _translations = translations;
        _general = general;
        _folders = folders;
        _text = text;
        _screen = screen;
        _appearance = appearance;
        _about = about;
        _updates = updates;
        _remote = remote;
        Pages = new ObservableCollection<SettingsPage>
        {
            Page("folders", "Nav_MediaFolders", "Media Folders", "FolderIcon"),
            Page("language", "Nav_Language", "Language", "LanguageIcon"),
            Page("playback", "Nav_Playback", "Playback", "PlayArrowIcon"),
            Page("remote", "Nav_RemoteControl", "Remote Control", "RemoteIcon"),
            Page("screen", "Nav_ScreenSelection", "Screen Selection", "MonitorIcon"),
            Page("appearance", "Nav_Appearance", "Appearance", "ContrastIcon"),
            Page("text", "Nav_Text", "Text", "PaletteIcon"),
            Page("wallpaper", "Nav_Wallpaper", "Wallpaper", "ImageIcon"),
            Page("updates", "Nav_Updates", "Updates", "UpdateIcon"),
            Page("about", "Nav_About", "About", "InfoIcon")
        };
        SelectedPage = Pages[0];
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the sidebar pages in display order.</summary>
    public ObservableCollection<SettingsPage> Pages { get; }

    /// <summary>Gets the small caption above the page list.</summary>
    public string SettingsCaption => Text("Label_Settings_Title", "SETTINGS");

    /// <summary>Gets the window title.</summary>
    public string WindowTitle => Text("Title_Settings", "Settings");

    /// <summary>Gets or sets the selected sidebar page.</summary>
    [ObservableProperty]
    private SettingsPage? _selectedPage;

    /// <summary>
    /// Selects a sidebar page by its id. An unknown id leaves the current page.
    /// </summary>
    /// <param name="id">The page id, such as <c>folders</c>.</param>
    public void ShowPage(string id)
    {
        var page = Pages.FirstOrDefault(candidate => candidate.Id == id);
        if (page is not null)
            SelectedPage = page;
    }

    /// <summary>Gets the view model shown in the content area.</summary>
    [ObservableProperty]
    private object? _currentPage;

    partial void OnSelectedPageChanged(SettingsPage? value)
    {
        CurrentPage = value is null
            ? null
            : PageContent(value);
    }

    private object PageContent(SettingsPage page)
    {
        if (page.Id == "folders" && _folders is not null)
            return _folders;
        if (page.Id == "language" && _general is not null)
            return _general;
        if (page.Id == "playback" && _general is not null)
            return new PlaybackSettingsPage(_general);
        if (page.Id == "remote" && _remote is not null)
            return _remote;
        if (page.Id == "text" && _text is not null)
            return _text;
        if (page.Id == "wallpaper" && _text is not null)
            return new WallpaperSettingsPage(_text);
        if (page.Id == "screen" && _screen is not null)
            return _screen;
        if (page.Id == "appearance" && _appearance is not null)
            return _appearance;
        if (page.Id == "about" && _about is not null)
            return _about;
        if (page.Id == "updates" && _updates is not null)
            return _updates;

        return new PlaceholderPageViewModel(page.Title, Text("Label_ComingSoon", "Coming soon"));
    }

    /// <summary>
    /// Stops this window and its pages from listening for language changes.
    /// </summary>
    public void Dispose()
    {
        _languageWatch.Dispose();
        _general?.Dispose();
        _folders?.Dispose();
        _text?.Dispose();
        _screen?.Dispose();
        _appearance?.Dispose();
        _about?.Dispose();
        _updates?.Dispose();
    }

    private void RefreshLabels()
    {
        foreach (var page in Pages)
            page.Retitle(Text);

        OnPropertyChanged(nameof(SettingsCaption));
        OnPropertyChanged(nameof(WindowTitle));
        if (CurrentPage is PlaceholderPageViewModel && SelectedPage is not null)
            CurrentPage = new PlaceholderPageViewModel(SelectedPage.Title, Text("Label_ComingSoon", "Coming soon"));
    }

    private SettingsPage Page(string id, string titleKey, string fallback, string iconKey) =>
        new(id, titleKey, iconKey, Text(titleKey, fallback), fallback);

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;
}
