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
using System.Threading;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Drives;
using Adoracion.Core.Favorites;
using Adoracion.Core.Library;
using Adoracion.Core.Localization;
using Adoracion.Core.Playlists;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Library search, favorites, tabs, play, and reveal. The revealer records a path and starts no process.
/// </summary>
public class LibraryViewModelTests
{
    /// <summary>
    /// The constructor returns before a slow folder scan finishes. Focusing that tab shows the spinner, then the rows.
    /// </summary>
    [Fact]
    public void A_focused_tab_loads_after_the_library_opens()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-lazy-" + Guid.NewGuid().ToString("N"));
        var hymns = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
        Directory.CreateDirectory(hymns);
        File.WriteAllBytes(Path.Combine(hymns, "hymn-a.mp3"), []);
        var held = new HeldScanner();
        try
        {
            var viewModel = new LibraryViewModel(
                new FakePlaybackService(),
                new FakeFavoriteStore(new MediaPathComparer(ignoreCase: true)),
                new RecordingReveal(),
                new QuietDialogs(),
                held,
                root,
                legacyFolder: null,
                configuredFolders: Array.Empty<string>());

            Assert.True(viewModel.IsLoading);
            Assert.False(viewModel.ShowRows);
            Assert.False(viewModel.ShowEmpty);
            Assert.Empty(viewModel.Visible);
            Assert.False(viewModel.Tabs[0].IsLoaded);

            held.Release.Set();
            viewModel.WaitForSelectedTab();

            Assert.False(viewModel.IsLoading);
            Assert.True(viewModel.Tabs[0].IsLoaded);
            Assert.Contains(viewModel.Visible, row => row.Name == "hymn-a.mp3");
        }
        finally
        {
            held.Release.Set();
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Search narrows the current tab, and an empty search restores it.
    /// </summary>
    [Fact]
    public void Search_filters_the_current_tab_and_an_empty_filter_restores_it()
    {
        using var library = TempLibrary.Create();
        library.ViewModel.Search = "hymn-a";
        Assert.Single(library.ViewModel.Visible);
        Assert.Equal("hymn-a.mp3", library.ViewModel.Visible[0].Name);

        library.ViewModel.Search = string.Empty;
        Assert.Equal(2, library.ViewModel.Visible.Count);
    }

    /// <summary>
    /// An extra folder saved in settings opens its own tab. The hymns tab keeps only the hymns folder.
    /// </summary>
    [Fact]
    public void Saved_media_folder_stays_off_the_hymns_tab()
    {
        using var library = TempLibrary.Create(includeSavedFolder: true);

        Assert.Equal(2, library.ViewModel.Visible.Count);
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");
        var tab = library.ViewModel.Tabs.Single(candidate => candidate.Folder == library.ExtraFolder);
        Assert.Equal("Choir", tab.Title);
        Assert.True(tab.CanClose);
        Assert.False(tab.IsLoaded);
        library.ViewModel.SelectedTab = tab;
        library.ViewModel.WaitForSelectedTab();
        Assert.Contains(tab.Files, row => row.Name == "choir.mp3");
        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);
    }

    /// <summary>
    /// A saved folder inside the hymns directory is listed on its tab. Closing that tab returns the files to hymns.
    /// </summary>
    [Fact]
    public void A_saved_folder_inside_hymns_stays_off_the_hymns_tab()
    {
        using var library = TempLibrary.Create(includeSavedFolder: true, nestSavedFolder: true);

        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");
        var tab = library.ViewModel.Tabs.Single(candidate => candidate.CanClose);
        Assert.Equal("Season", tab.Title);
        library.ViewModel.SelectedTab = tab;
        library.ViewModel.WaitForSelectedTab();
        Assert.Contains(tab.Files, row => row.Name == "choir.mp3");

        library.ViewModel.HideMediaFolder(library.ExtraFolder);
        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        library.ViewModel.WaitForSelectedTab();

        Assert.Contains(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");
    }

    /// <summary>
    /// Opening a folder that already sits inside the hymns directory moves its files onto that tab.
    /// </summary>
    [Fact]
    public void Showing_a_folder_inside_hymns_removes_its_files_from_the_hymns_tab()
    {
        using var library = TempLibrary.Create(nestSavedFolder: true);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "choir.mp3");

        library.ViewModel.ShowMediaFolder(library.ExtraFolder);
        library.ViewModel.WaitForSelectedTab();

        var tab = library.ViewModel.Tabs.Single(candidate => candidate.Folder == library.ExtraFolder);
        Assert.Contains(tab.Files, row => row.Name == "choir.mp3");
        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        library.ViewModel.WaitForSelectedTab();
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");

        library.ViewModel.HideMediaFolder(library.ExtraFolder);
        library.ViewModel.WaitForSelectedTab();
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "choir.mp3");
    }

    /// <summary>
    /// Adding a media folder opens its tab and selects it. The hymns tab does not gain those files.
    /// </summary>
    [Fact]
    public void Adding_a_media_folder_opens_and_selects_its_tab()
    {
        using var library = TempLibrary.Create();
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.Folder == library.ExtraFolder);

        library.ViewModel.ShowMediaFolder(library.ExtraFolder);
        library.ViewModel.WaitForSelectedTab();

        var tab = library.ViewModel.Tabs.Single(candidate => candidate.Folder == library.ExtraFolder);
        Assert.Equal("Choir", tab.Title);
        Assert.True(tab.CanClose);
        Assert.Same(tab, library.ViewModel.SelectedTab);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "choir.mp3");

        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        library.ViewModel.WaitForSelectedTab();
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");

        library.ViewModel.ShowMediaFolder(Path.Combine(library.Root, "missing"));
        Assert.Single(library.ViewModel.Tabs, candidate => candidate.CanClose);

        library.ViewModel.ShowMediaFolder(library.HymnsFolder);
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);
        Assert.Single(library.ViewModel.Tabs, candidate => candidate.CanClose);

        library.ViewModel.HideMediaFolder(library.ExtraFolder);
        library.ViewModel.WaitForSelectedTab();

        Assert.DoesNotContain(library.ViewModel.Tabs, candidate => candidate.Folder == library.ExtraFolder);
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "choir.mp3");
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");
    }

    /// <summary>
    /// Play asks the playback port for the row. Reveal asks for a file, a folder, or the parent of a missing file.
    /// </summary>
    [Fact]
    public async Task Play_and_reveal_use_the_file_or_the_folder()
    {
        using var library = TempLibrary.Create();
        var file = library.ViewModel.Visible.Single(row => row.Name == "hymn-a.mp3");

        await library.ViewModel.PlayCommand.ExecuteAsync(file);
        Assert.Contains("play:" + file.FilePath, library.Playback.Calls);

        library.ViewModel.RevealItemCommand.Execute(file.FilePath);
        Assert.Equal(file.FilePath, library.Reveal.Last);

        library.ViewModel.RevealItemCommand.Execute(library.ExtraFolder);
        Assert.Equal(library.ExtraFolder, library.Reveal.Last);

        var missing = Path.Combine(library.HymnsFolder, "missing.mp3");
        library.ViewModel.RevealItemCommand.Execute(missing);
        Assert.Equal(library.HymnsFolder, library.Reveal.Last);

        library.ViewModel.OpenHymnsFolderCommand.Execute(null);
        var hymns = new HymnLibraryLocation().Resolve(library.Root, legacyFolder: null, _ => true);
        Assert.Equal(hymns, library.Reveal.Last);
        Assert.Equal(library.HymnsFolder, library.Reveal.Last);
    }

    /// <summary>
    /// The right-click label is Menu_OpenInExplorer. Without a catalog it stays the English fallback.
    /// </summary>
    [Fact]
    public void The_open_menu_label_comes_from_the_catalog()
    {
        using var fallback = TempLibrary.Create();
        Assert.Equal("Open in Explorer", fallback.ViewModel.OpenInExplorerLabel);

        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Language, "es");
        var spanish = new Translations(settings, new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string> { ["Menu_OpenInExplorer"] = "Abrir en Explorador" }
        });
        using var library = TempLibrary.Create(translations: spanish);
        Assert.Equal("Abrir en Explorador", library.ViewModel.OpenInExplorerLabel);
    }

    /// <summary>
    /// A video played from the library reaches the audience window.
    /// </summary>
    [Fact]
    public async Task Playing_a_video_shows_it_on_the_audience_window()
    {
        using var library = TempLibrary.Create();
        var audience = new AudienceViewModel(library.Playback);
        var path = Path.Combine(library.HymnsFolder, "sermon.mp4");
        File.WriteAllBytes(path, Array.Empty<byte>());

        await library.ViewModel.PlayCommand.ExecuteAsync(
            new Adoracion.Core.Media.MediaFile { Name = "sermon.mp4", FilePath = path, Type = Adoracion.Core.Media.MediaType.Video });

        Assert.True(audience.IsVideoVisible);
    }

    /// <summary>
    /// A favorite shows on the row and on the favorites tab, and persists in the store.
    /// </summary>
    [Fact]
    public void Favorite_toggle_updates_the_row_the_tab_and_the_store()
    {
        using var library = TempLibrary.Create();
        var file = library.ViewModel.Visible.Single(row => row.Name == "hymn-a.mp3");

        library.ViewModel.ToggleFavoriteCommand.Execute(file);
        Assert.True(file.IsFavorite);
        Assert.True(library.Favorites.Contains(file.FilePath!));

        library.ViewModel.SelectFavoritesCommand.Execute(null);
        Assert.Equal(LibraryViewModel.FavoritesTitle, library.ViewModel.SelectedTab!.Title);
        Assert.Contains(library.ViewModel.Visible, row => row.FilePath == file.FilePath);

        library.ViewModel.ToggleFavoriteCommand.Execute(file);
        Assert.False(file.IsFavorite);
        Assert.False(library.Favorites.Contains(file.FilePath!));
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.FilePath == file.FilePath);
    }

    /// <summary>
    /// A path stored as a favorite is listed even when it is not in the playlist or an open folder.
    /// </summary>
    [Fact]
    public void A_stored_favorite_outside_the_open_tabs_is_listed()
    {
        using var library = TempLibrary.Create();
        var path = Path.Combine(library.Root, "kept.mp3");
        library.Favorites.Add(path);

        library.ViewModel.RefreshFavorites();
        library.ViewModel.SelectFavoritesCommand.Execute(null);

        var row = Assert.Single(library.ViewModel.Visible);
        Assert.Equal("kept.mp3", row.Name);
        Assert.Equal(path, row.FilePath);
    }

    /// <summary>
    /// The Favoritos X removes the path and clears the playlist star. The playlist row stays.
    /// </summary>
    [Fact]
    public void Favorites_remove_clears_the_playlist_star_and_leaves_the_row()
    {
        using var library = TempLibrary.Create();
        var file = library.ViewModel.Visible.Single(row => row.Name == "hymn-a.mp3");
        var playlist = new PlaylistViewModel(
            new PlaylistSession(),
            library.Playback,
            new QuietDialogs(),
            favorites: library.Favorites);
        playlist.Add(file);
        playlist.FavoritesChanged = library.ViewModel.RefreshFavorites;
        library.ViewModel.FavoritesChanged = playlist.RefreshFavoriteMarks;

        playlist.ToggleFavoriteCommand.Execute(playlist.Items[0]);
        library.ViewModel.SelectFavoritesCommand.Execute(null);
        Assert.Contains(library.ViewModel.Visible, row => row.FilePath == file.FilePath);
        Assert.True(playlist.Items[0].IsFavorite);

        library.ViewModel.RemoveFavoriteCommand.Execute(library.ViewModel.Visible.Single(row => row.FilePath == file.FilePath));

        Assert.False(playlist.Items[0].IsFavorite);
        Assert.False(library.Favorites.Contains(file.FilePath!));
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.FilePath == file.FilePath);
        Assert.Equal(file.FilePath, playlist.Items[0].Path);
        Assert.Empty(library.Playback.Calls);
    }

    /// <summary>
    /// The add button sends the row to the playlist.
    /// </summary>
    [Fact]
    public void Add_to_playlist_sends_the_row()
    {
        using var library = TempLibrary.Create();
        var file = library.ViewModel.Visible[0];
        object? sent = null;
        library.ViewModel.Enqueue = row => sent = row;

        library.ViewModel.AddToPlaylistCommand.Execute(file);

        Assert.Same(file, sent);
    }

    /// <summary>
    /// The add-tab button asks the window to open Settings. Close still removes an extra folder tab. Hymns stays.
    /// </summary>
    [Fact]
    public void Add_tab_opens_folder_settings_and_close_removes_an_extra_tab()
    {
        using var library = TempLibrary.Create();
        var opened = 0;
        library.ViewModel.OpenFolderSettings = () => opened++;
        var before = library.ViewModel.Tabs.Count;

        library.ViewModel.AddTabCommand.Execute(null);

        Assert.Equal(1, opened);
        Assert.Equal(before, library.ViewModel.Tabs.Count);
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.Folder == library.ExtraFolder);

        library.ViewModel.ShowMediaFolder(library.ExtraFolder);
        var added = library.ViewModel.Tabs.Single(tab => tab.Folder == library.ExtraFolder);
        library.ViewModel.CloseTabCommand.Execute(added);
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.Folder == library.ExtraFolder);

        var hymns = library.ViewModel.Tabs.Single(tab => tab.Title == LibraryViewModel.HymnsTitle);
        library.ViewModel.CloseTabCommand.Execute(hymns);
        Assert.Contains(library.ViewModel.Tabs, tab => tab.Title == LibraryViewModel.HymnsTitle);
    }

    /// <summary>
    /// Changing the hymns folder lists that folder and reveals it. An extra tab for the same folder closes.
    /// </summary>
    [Fact]
    public void Changing_the_hymns_folder_rescans_that_tab()
    {
        using var library = TempLibrary.Create();
        var moved = Path.Combine(library.Root, "Moved");
        Directory.CreateDirectory(moved);
        File.WriteAllBytes(Path.Combine(moved, "moved.mp3"), []);
        library.ViewModel.ShowMediaFolder(moved);

        library.ViewModel.RetargetHymns(moved);
        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        library.ViewModel.WaitForSelectedTab();

        Assert.Equal(moved, library.ViewModel.Tabs[0].Folder);
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.CanClose && tab.Folder == moved);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "moved.mp3");
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "hymn-a.mp3");

        library.ViewModel.OpenHymnsFolderCommand.Execute(null);
        Assert.Equal(moved, library.Reveal.Last);
    }

    /// <summary>
    /// The USB tab is absent until a flash drive is connected, then it lists that drive and leaves when the drive does.
    /// A drive that appears after startup selects the tab. A later refresh keeps the operator's selection.
    /// </summary>
    [Fact]
    public void Usb_tab_appears_only_while_a_flash_drive_is_connected()
    {
        using var library = TempLibrary.Create();
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);

        library.Drives.Volumes.Add(new DriveVolume("C", "System", library.HymnsFolder, isSystem: true));
        library.ViewModel.RefreshDrives();
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);

        library.Drives.Volumes.Clear();
        File.WriteAllBytes(Path.Combine(library.Stick, "live.mp3"), Array.Empty<byte>());
        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.ViewModel.RefreshDrives();
        library.ViewModel.WaitForSelectedTab();

        var usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(2, library.ViewModel.Tabs.IndexOf(usb));
        Assert.Same(usb, library.ViewModel.SelectedTab);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "live.mp3");

        library.ViewModel.SelectedTab = library.ViewModel.Tabs[0];
        library.ViewModel.RefreshDrives();
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);

        library.ViewModel.SelectedTab = usb;
        library.ViewModel.RefreshDrives();
        Assert.Same(usb, library.ViewModel.SelectedTab);

        library.Drives.Volumes.Clear();
        library.ViewModel.RefreshDrives();
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);

        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.ViewModel.RefreshDrives();
        library.ViewModel.SelectFavoritesCommand.Execute(null);
        library.Drives.Volumes.Clear();
        library.ViewModel.RefreshDrives();
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(LibraryViewModel.FavoritesTitle, library.ViewModel.SelectedTab!.Title);

        File.WriteAllBytes(Path.Combine(library.Stick, "second.mp3"), Array.Empty<byte>());
        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.ViewModel.RefreshDrives();
        library.ViewModel.WaitForSelectedTab();
        Assert.Same(library.ViewModel.Tabs.Single(tab => tab.IsUsb), library.ViewModel.SelectedTab);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "second.mp3");
    }

    /// <summary>
    /// A flash drive that is already connected at startup shows the tab and leaves hymns selected.
    /// </summary>
    [Fact]
    public void A_connected_drive_at_startup_shows_the_usb_tab_on_hymns()
    {
        using var library = TempLibrary.Create(connectDrive: true);

        Assert.Contains(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);

        library.ViewModel.RefreshDrives();
        Assert.Equal(LibraryViewModel.HymnsTitle, library.ViewModel.SelectedTab!.Title);
    }

    /// <summary>
    /// One external stick shows the USB tab and does not offer a picker. A second stick adds the picker and keeps that root. The system volume is not a choice.
    /// </summary>
    [Fact]
    public void One_drive_has_no_picker()
    {
        using var library = TempLibrary.Create();
        library.Drives.Volumes.Add(new DriveVolume("C", "System", library.HymnsFolder, isSystem: true));
        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.ViewModel.RefreshDrives();

        var usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.False(usb.HasDrivePicker);
        var choice = Assert.Single(usb.DriveChoices);
        Assert.Equal("HYMNS", choice.Name);
        Assert.Equal("E", usb.SelectedDriveId);
        Assert.Equal(library.Stick, usb.Folder);

        var choir = Path.Combine(library.Root, "choir-stick");
        Directory.CreateDirectory(choir);
        library.Drives.Volumes.Add(new DriveVolume("F", "CHOIR", choir, isSystem: false));
        library.ViewModel.RefreshDrives();

        usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.True(usb.HasDrivePicker);
        Assert.Equal(library.Stick, usb.Folder);
        Assert.Equal(new[] { "HYMNS", "CHOIR" }, usb.DriveChoices.Select(volume => volume.Name).ToArray());
    }

    /// <summary>
    /// Two sticks are both offered. Choosing one stores that id, lists that root, and a later refresh keeps it.
    /// </summary>
    [Fact]
    public void Choosing_a_drive_lists_that_root_and_a_later_refresh_keeps_it()
    {
        using var library = TempLibrary.Create();
        var choir = Path.Combine(library.Root, "choir-stick");
        Directory.CreateDirectory(choir);
        File.WriteAllBytes(Path.Combine(library.Stick, "first.mp3"), []);
        File.WriteAllBytes(Path.Combine(choir, "second.mp3"), []);
        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.Drives.Volumes.Add(new DriveVolume("F", "CHOIR", choir, isSystem: false));
        library.ViewModel.RefreshDrives();

        var usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.True(usb.HasDrivePicker);
        Assert.Equal(new[] { "HYMNS", "CHOIR" }, usb.DriveChoices.Select(volume => volume.Name).ToArray());
        Assert.Equal("E", usb.SelectedDriveId);
        Assert.Equal(library.Stick, usb.Folder);

        library.ViewModel.SelectDriveCommand.Execute("F");
        library.ViewModel.WaitForSelectedTab();

        usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal("F", usb.SelectedDriveId);
        Assert.Equal(choir, usb.Folder);
        Assert.Contains(library.ViewModel.Visible, row => row.Name == "second.mp3");
        Assert.DoesNotContain(library.ViewModel.Visible, row => row.Name == "first.mp3");

        library.ViewModel.RefreshDrives();
        usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal("F", usb.SelectedDriveId);
        Assert.Equal(choir, usb.Folder);
    }

    /// <summary>
    /// A removed stick clears the selection only when it was the selected one. The tab then lists a stick that remains.
    /// </summary>
    [Fact]
    public void A_removed_selected_drive_clears_and_the_tab_follows_one_that_remains()
    {
        using var library = TempLibrary.Create();
        var choir = Path.Combine(library.Root, "choir-stick");
        var altar = Path.Combine(library.Root, "altar-stick");
        Directory.CreateDirectory(choir);
        Directory.CreateDirectory(altar);
        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.Drives.Volumes.Add(new DriveVolume("F", "CHOIR", choir, isSystem: false));
        library.Drives.Volumes.Add(new DriveVolume("G", "ALTAR", altar, isSystem: false));
        library.ViewModel.RefreshDrives();
        library.ViewModel.SelectDriveCommand.Execute("G");

        library.Drives.Volumes.RemoveAll(volume => volume.Id == "F");
        library.ViewModel.RefreshDrives();
        var usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal("G", usb.SelectedDriveId);
        Assert.Equal(altar, usb.Folder);

        library.Drives.Volumes.RemoveAll(volume => volume.Id == "G");
        library.ViewModel.RefreshDrives();
        usb = Assert.Single(library.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal("E", usb.SelectedDriveId);
        Assert.Equal(library.Stick, usb.Folder);
        Assert.False(usb.HasDrivePicker);
    }

    /// <summary>
    /// An empty snapshot leaves the USB tab hidden, including after the last stick is removed.
    /// </summary>
    [Fact]
    public void An_empty_snapshot_leaves_the_usb_tab_hidden()
    {
        using var library = TempLibrary.Create();
        var thrown = Record.Exception(() => library.ViewModel.RefreshDrives());
        Assert.Null(thrown);
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);

        library.Drives.Volumes.Add(new DriveVolume("E", "HYMNS", library.Stick, isSystem: false));
        library.ViewModel.RefreshDrives();
        Assert.Contains(library.ViewModel.Tabs, tab => tab.IsUsb);

        library.Drives.Volumes.Clear();
        thrown = Record.Exception(() => library.ViewModel.RefreshDrives());
        Assert.Null(thrown);
        Assert.DoesNotContain(library.ViewModel.Tabs, tab => tab.IsUsb);
    }

    private sealed class TempLibrary : IDisposable
    {
        private TempLibrary(string root, LibraryViewModel viewModel, FakePlaybackService playback, RecordingReveal reveal, FakeFavoriteStore favorites, string extra, ScriptedDrives drives, string stick)
        {
            Root = root;
            ViewModel = viewModel;
            Playback = playback;
            Reveal = reveal;
            Favorites = favorites;
            ExtraFolder = extra;
            Drives = drives;
            Stick = stick;
            HymnsFolder = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
        }

        public string Root { get; }

        public LibraryViewModel ViewModel { get; }

        public FakePlaybackService Playback { get; }

        public RecordingReveal Reveal { get; }

        public FakeFavoriteStore Favorites { get; }

        public string ExtraFolder { get; }

        public ScriptedDrives Drives { get; }

        public string Stick { get; }

        public string HymnsFolder { get; }

        public static TempLibrary Create(bool includeSavedFolder = false, bool connectDrive = false, Translations? translations = null, bool nestSavedFolder = false)
        {
            var root = Path.Combine(Path.GetTempPath(), "adoracion-library-" + Guid.NewGuid().ToString("N"));
            var hymns = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
            var extra = nestSavedFolder ? Path.Combine(hymns, "Season") : Path.Combine(root, "Choir");
            var stick = Path.Combine(root, "stick");
            Directory.CreateDirectory(hymns);
            Directory.CreateDirectory(extra);
            Directory.CreateDirectory(stick);
            File.WriteAllBytes(Path.Combine(hymns, "hymn-a.mp3"), Array.Empty<byte>());
            File.WriteAllBytes(Path.Combine(hymns, "hymn-b.mp3"), Array.Empty<byte>());
            File.WriteAllBytes(Path.Combine(extra, "choir.mp3"), Array.Empty<byte>());

            var drives = new ScriptedDrives();
            if (connectDrive)
                drives.Volumes.Add(new DriveVolume("E", "HYMNS", stick, isSystem: false));

            var playback = new FakePlaybackService();
            var reveal = new RecordingReveal();
            var favorites = new FakeFavoriteStore(new MediaPathComparer(ignoreCase: true));
            var viewModel = new LibraryViewModel(
                playback,
                favorites,
                reveal,
                new QuietDialogs(),
                new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true)),
                root,
                legacyFolder: null,
                configuredFolders: new[] { extra },
                translations: translations,
                mediaFolders: includeSavedFolder ? new[] { extra } : null,
                drives: drives);
            viewModel.WaitForSelectedTab();

            return new TempLibrary(root, viewModel, playback, reveal, favorites, extra, drives, stick);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    private sealed class HeldScanner : HymnLibraryScanner
    {
        public ManualResetEventSlim Release { get; } = new(false);

        public HeldScanner()
            : base(new MediaPathComparer(ignoreCase: true))
        {
        }

        public override IReadOnlyList<Adoracion.Core.Media.MediaFile> Scan(IEnumerable<string> folders)
        {
            Release.Wait(TimeSpan.FromSeconds(8));
            return base.Scan(folders);
        }
    }

    private sealed class ScriptedDrives : IDriveSource
    {
        public List<DriveVolume> Volumes { get; } = [];

        public IReadOnlyList<DriveVolume> Snapshot() => Volumes.ToArray();
    }

    private sealed class RecordingReveal : IFileReveal
    {
        public string? Last { get; private set; }

        public void Reveal(string path) => Last = path;
    }

    private sealed class QuietDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);
    }
}
