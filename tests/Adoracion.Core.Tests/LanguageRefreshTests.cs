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

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Displays;
using Adoracion.Core.Favorites;
using Adoracion.Core.Library;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Core.Themes;
using Adoracion.Core.Updates;

namespace Adoracion.Core.Tests;

/// <summary>
/// A language choice rewrites labels that are already on screen.
/// </summary>
public class LanguageRefreshTests
{
    /// <summary>
    /// The selector stores the code and every open surface reads the new language.
    /// </summary>
    [Fact]
    public async Task Selecting_a_language_rewrites_labels_that_were_already_showing()
    {
        using var desk = Desk.Open();
        var raised = new List<string>();
        desk.General.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? string.Empty);
        desk.Settings.PropertyChanged += (_, e) => raised.Add("settings:" + e.PropertyName);
        desk.LanguagePage.PropertyChanged += (_, e) => raised.Add("nav:" + e.PropertyName);
        desk.Hymns.PropertyChanged += (_, e) => raised.Add("tab:" + e.PropertyName);
        desk.Playlist.PropertyChanged += (_, e) => raised.Add("playlist:" + e.PropertyName);
        desk.Folders.PropertyChanged += (_, e) => raised.Add("folders:" + e.PropertyName);
        desk.Folders.Folders[0].PropertyChanged += (_, e) => raised.Add("row:" + e.PropertyName);
        desk.Text.PropertyChanged += (_, e) => raised.Add("text:" + e.PropertyName);
        desk.Screen.PropertyChanged += (_, e) => raised.Add("screen:" + e.PropertyName);
        desk.Screen.Screens[0].PropertyChanged += (_, e) => raised.Add("display:" + e.PropertyName);
        desk.Appearance.PropertyChanged += (_, e) => raised.Add("appearance:" + e.PropertyName);
        desk.About.PropertyChanged += (_, e) => raised.Add("about:" + e.PropertyName);
        desk.Updates.PropertyChanged += (_, e) => raised.Add("updates:" + e.PropertyName);

        await desk.Updates.CheckCommand.ExecuteAsync(null);
        desk.Folders.DraftPath = "not-a-real-folder";
        Assert.Equal("That path is not a folder.", desk.Folders.PathError);

        desk.General.SelectedLanguage = desk.General.Languages.Single(option => option.Code == "es");

        Assert.Equal("es", desk.Translations.Language);
        Assert.Equal("Idioma", desk.General.Title);
        Assert.Equal("Idioma", desk.General.LanguageLabel);
        Assert.Equal("Registro", desk.General.LoggingLabel);
        Assert.Equal("Limita la salida de video del motor a 720p", desk.General.CapVideo720Label);
        Assert.Equal("Avance del fundido al siguiente (ms)", desk.General.CrossfadeForwardLabel);
        Assert.Equal("Reproducción", desk.General.PlaybackTitle);
        Assert.Equal("Atajos de teclado", desk.General.ShortcutsTitle);
        Assert.Equal("Reproducir / Pausar", desk.General.Shortcuts[0].Action);
        Assert.Equal("Idioma", desk.LanguagePage.Title);
        Assert.Equal("AJUSTES", desk.Settings.SettingsCaption);
        Assert.Equal("Ajustes", desk.Settings.WindowTitle);
        Assert.Equal("Himnos", desk.Hymns.DisplayTitle);
        Assert.Equal("Buscar...", desk.Library.SearchPlaceholder);
        Assert.Equal("Lista", desk.Playlist.TitleText);
        Assert.Equal("Nombre", desk.Playlist.ColumnName);
        Assert.Equal("Carpetas", desk.Folders.Title);
        Assert.Equal("Himnos", desk.Folders.HymnsLabel);
        Assert.Equal("Carpeta rastreada - 1 archivos", desk.Folders.Folders[0].Detail);
        Assert.Equal("Esa ruta no es una carpeta.", desk.Folders.PathError);
        Assert.Equal("Texto", desk.Text.Title);
        Assert.Equal("Fondo", desk.Text.WallpaperTitle);
        Assert.Equal("Pantalla", desk.Screen.Title);
        Assert.Equal("DISPLAY1 (Principal)", desk.Screen.Screens[0].Label);
        Assert.Equal("Apariencia", desk.Appearance.Title);
        Assert.Equal("Estándar", desk.Appearance.Themes[0].Label);
        Assert.Equal("Acerca de", desk.About.Title);
        Assert.Equal("Versión 1.2.3", desk.About.VersionText);
        Assert.Equal("Sitio", desk.About.Links[0].Label);
        Assert.Equal("Actualizaciones", desk.Updates.Title);
        Assert.Equal("Sin novedades.", desk.Updates.StatusText);
        Assert.Contains(nameof(GeneralSettingsViewModel.Title), raised);
        Assert.Contains(nameof(GeneralSettingsViewModel.LoggingLabel), raised);
        Assert.Contains(nameof(GeneralSettingsViewModel.CapVideo720Label), raised);
        Assert.Contains(nameof(GeneralSettingsViewModel.CrossfadeForwardLabel), raised);
        Assert.Contains(nameof(GeneralSettingsViewModel.Shortcuts), raised);
        Assert.Contains("settings:" + nameof(SettingsViewModel.WindowTitle), raised);
        Assert.Contains("nav:" + nameof(SettingsPage.Title), raised);
        Assert.Contains("tab:" + nameof(LibraryTab.DisplayTitle), raised);
        Assert.Contains("playlist:" + nameof(PlaylistViewModel.ColumnName), raised);
        Assert.Contains("folders:" + nameof(FoldersSettingsViewModel.Title), raised);
        Assert.Contains("folders:" + nameof(FoldersSettingsViewModel.HymnsLabel), raised);
        Assert.Contains("row:" + nameof(MediaFolderRow.Detail), raised);
        Assert.Contains("text:" + nameof(TextWallpaperViewModel.WallpaperTitle), raised);
        Assert.Contains("screen:" + nameof(ScreenSettingsViewModel.Title), raised);
        Assert.Contains("display:" + nameof(ScreenOption.Label), raised);
        Assert.Contains("appearance:" + nameof(AppearanceSettingsViewModel.Title), raised);
        Assert.Contains("about:" + nameof(AboutSettingsViewModel.Links), raised);
        Assert.Contains("updates:" + nameof(UpdatesSettingsViewModel.StatusText), raised);
    }

    /// <summary>
    /// A closed settings window drops its listen. The library, which stays open, keeps updating.
    /// </summary>
    [Fact]
    public void Closing_settings_stops_that_window_and_leaves_the_library_listening()
    {
        using var desk = Desk.Open();
        desk.General.SelectedLanguage = desk.General.Languages.Single(option => option.Code == "es");
        desk.Settings.Dispose();

        var raised = new List<string>();
        desk.General.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? string.Empty);
        desk.Translations.SetLanguage("en");

        Assert.Empty(raised);
        Assert.Equal("Idioma", desk.LanguagePage.Title);
        Assert.Equal("Hymns", desk.Hymns.DisplayTitle);
        Assert.Equal("Playlist", desk.Playlist.TitleText);
    }

    private sealed class Desk : IDisposable
    {
        private readonly string _root;

        private Desk(
            string root,
            Translations translations,
            SettingsViewModel settings,
            GeneralSettingsViewModel general,
            LibraryViewModel library,
            PlaylistViewModel playlist,
            FoldersSettingsViewModel folders,
            TextWallpaperViewModel text,
            ScreenSettingsViewModel screen,
            AppearanceSettingsViewModel appearance,
            AboutSettingsViewModel about,
            UpdatesSettingsViewModel updates)
        {
            _root = root;
            Translations = translations;
            Settings = settings;
            General = general;
            Library = library;
            Playlist = playlist;
            Folders = folders;
            Text = text;
            Screen = screen;
            Appearance = appearance;
            About = about;
            Updates = updates;
        }

        public Translations Translations { get; }

        public SettingsViewModel Settings { get; }

        public GeneralSettingsViewModel General { get; }

        public LibraryViewModel Library { get; }

        public PlaylistViewModel Playlist { get; }

        public FoldersSettingsViewModel Folders { get; }

        public TextWallpaperViewModel Text { get; }

        public ScreenSettingsViewModel Screen { get; }

        public AppearanceSettingsViewModel Appearance { get; }

        public AboutSettingsViewModel About { get; }

        public UpdatesSettingsViewModel Updates { get; }

        public SettingsPage LanguagePage => Settings.Pages.Single(page => page.Id == "language");

        public LibraryTab Hymns => Library.Tabs[0];

        public static Desk Open()
        {
            var root = Path.Combine(Path.GetTempPath(), "adoracion-language-" + Guid.NewGuid().ToString("N"));
            var hymns = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
            Directory.CreateDirectory(hymns);
            File.WriteAllBytes(Path.Combine(hymns, "hymn.mp3"), Array.Empty<byte>());

            var store = new FakeSettingsStore();
            var translations = new Translations(store, Catalog());
            var dialogs = new QuietDialogs();
            var general = new GeneralSettingsViewModel(store, translations, false, EnginePlatform.Linux);
            var folders = new FoldersSettingsViewModel(store, dialogs, hymns, translations);
            var text = new TextWallpaperViewModel(store, translations);
            var screen = new ScreenSettingsViewModel(store, new OneScreen(), translations);
            var appearance = new AppearanceSettingsViewModel(
                store,
                new AcceptingApplier(),
                new IdleReveal(),
                Path.Combine(root, "Themes"),
                () => Array.Empty<ThemeManifest>(),
                translations);
            var about = new AboutSettingsViewModel(translations, "1.2.3");
            var updates = new UpdatesSettingsViewModel(
                new UpdateCheck(new SilentRelease()),
                UpdateChannel.Linux,
                translations,
                new Version(1, 0));
            var settings = new SettingsViewModel(translations, general, folders, text, screen, appearance, about, updates);
            var library = new LibraryViewModel(
                new FakePlaybackService(),
                new FakeFavoriteStore(new MediaPathComparer(ignoreCase: true)),
                new IdleReveal(),
                dialogs,
                new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true)),
                root,
                legacyFolder: null,
                configuredFolders: Array.Empty<string>(),
                translations);
            var playlist = new PlaylistViewModel(new PlaylistSession(), new FakePlaybackService(), dialogs, store, translations: translations);
            return new Desk(root, translations, settings, general, library, playlist, folders, text, screen, appearance, about, updates);
        }

        public void Dispose()
        {
            Settings.Dispose();
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalog() =>
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["__displayName"] = "English",
                    ["Section_Language_Title"] = "Language",
                    ["Label_Language"] = "Language",
                    ["Checkbox_Logging"] = "Logging",
                    ["Checkbox_CapVideo720"] = "Caps engine video output at 720p",
                    ["Label_CrossfadeForward"] = "Crossfade forward on next (ms)",
                    ["Section_Playback_Title"] = "Playback",
                    ["Section_Shortcuts_Title"] = "Keyboard Shortcuts (Hotkeys)",
                    ["Hotkey_PlayPause"] = "Play / Pause",
                    ["Nav_Language"] = "Language",
                    ["Label_Settings_Title"] = "SETTINGS",
                    ["Title_Settings"] = "Settings",
                    ["Tab_Hymns"] = "Hymns",
                    ["Placeholder_SearchLibrary"] = "Search...",
                    ["Label_Playlist"] = "Playlist",
                    ["Column_Name"] = "Name",
                    ["Section_MediaFolders_Title"] = "Folders",
                    ["Label_TrackedFolder_Prefix"] = "Tracked folder - ",
                    ["Label_Files_Suffix"] = " files",
                    ["Error_InvalidMediaFolder"] = "That path is not a folder.",
                    ["Section_Text_Title"] = "Text",
                    ["Section_Wallpaper_Title"] = "Wallpaper",
                    ["Section_ScreenSelection_Title"] = "Screen",
                    ["Label_Primary"] = "Primary",
                    ["Section_Appearance_Title"] = "Appearance",
                    ["Theme_Standard"] = "Standard",
                    ["Section_About_Title"] = "About",
                    ["Label_VersionInfo"] = "Version",
                    ["Link_OfficialWebsite"] = "Site",
                    ["Section_Updates_Title"] = "Updates",
                    ["Status_NoUpdate"] = "No update."
                },
                ["es"] = new Dictionary<string, string>
                {
                    ["__displayName"] = "Español",
                    ["Section_Language_Title"] = "Idioma",
                    ["Label_Language"] = "Idioma",
                    ["Checkbox_Logging"] = "Registro",
                    ["Checkbox_CapVideo720"] = "Limita la salida de video del motor a 720p",
                    ["Label_CrossfadeForward"] = "Avance del fundido al siguiente (ms)",
                    ["Section_Playback_Title"] = "Reproducción",
                    ["Section_Shortcuts_Title"] = "Atajos de teclado",
                    ["Hotkey_PlayPause"] = "Reproducir / Pausar",
                    ["Nav_Language"] = "Idioma",
                    ["Label_Settings_Title"] = "AJUSTES",
                    ["Title_Settings"] = "Ajustes",
                    ["Tab_Hymns"] = "Himnos",
                    ["Placeholder_SearchLibrary"] = "Buscar...",
                    ["Label_Playlist"] = "Lista",
                    ["Column_Name"] = "Nombre",
                    ["Section_MediaFolders_Title"] = "Carpetas",
                    ["Label_TrackedFolder_Prefix"] = "Carpeta rastreada - ",
                    ["Label_Files_Suffix"] = " archivos",
                    ["Error_InvalidMediaFolder"] = "Esa ruta no es una carpeta.",
                    ["Section_Text_Title"] = "Texto",
                    ["Section_Wallpaper_Title"] = "Fondo",
                    ["Section_ScreenSelection_Title"] = "Pantalla",
                    ["Label_Primary"] = "Principal",
                    ["Section_Appearance_Title"] = "Apariencia",
                    ["Theme_Standard"] = "Estándar",
                    ["Section_About_Title"] = "Acerca de",
                    ["Label_VersionInfo"] = "Versión",
                    ["Link_OfficialWebsite"] = "Sitio",
                    ["Section_Updates_Title"] = "Actualizaciones",
                    ["Status_NoUpdate"] = "Sin novedades."
                }
            };
    }

    private sealed class QuietDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);
    }

    private sealed class OneScreen : IDisplayLayout
    {
        public IReadOnlyList<DisplayScreen> Screens { get; } =
            [new DisplayScreen("DISPLAY1", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1)];

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public void RequestScreenDetails()
        {
        }
    }

    private sealed class AcceptingApplier : IThemeApplier
    {
        public ThemeApplyResult Apply(ThemeChoice choice) => new(true, null);
    }

    private sealed class IdleReveal : IFileReveal
    {
        public void Reveal(string path)
        {
        }
    }

    private sealed class SilentRelease : IReleaseSource
    {
        public Task<AppRelease> GetLatestAsync() => Task.FromResult(new AppRelease("v0.0.0.0", null));
    }
}
