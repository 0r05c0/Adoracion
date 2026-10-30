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
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Library tabs, search, favorites, play, and reveal. It does not reference Avalonia.
/// </summary>
public partial class LibraryViewModel : ObservableObject
{
    /// <summary>
    /// Gets the title of the hymns tab.
    /// </summary>
    public const string HymnsTitle = "Hymns";

    /// <summary>
    /// Gets the title of the favorites tab.
    /// </summary>
    public const string FavoritesTitle = "Favorites";

    private readonly IPlaybackService _playback;
    private readonly IFavoriteStore _favorites;
    private readonly IFileReveal _reveal;
    private readonly IDialogService _dialogs;
    private readonly HymnLibraryScanner _scanner;
    private readonly MediaPathComparer _paths;
    private readonly string _musicRoot;
    private readonly string? _legacyFolder;
    private readonly IReadOnlyList<string> _configuredFolders;
    private readonly LibraryTab _favoritesTab;

    /// <summary>
    /// Creates the library and loads the hymns folder.
    /// </summary>
    /// <param name="playback">Plays a chosen row.</param>
    /// <param name="favorites">Persists the favorite flag.</param>
    /// <param name="reveal">Opens a file or folder in the file manager.</param>
    /// <param name="dialogs">Reports a missing file.</param>
    /// <param name="scanner">Lists media in a folder.</param>
    /// <param name="musicRoot">The user's Music directory. Tests pass a temporary root.</param>
    /// <param name="legacyFolder">The legacy Hymns folder, or null.</param>
    /// <param name="configuredFolders">Folders the add-tab button can open.</param>
    public LibraryViewModel(
        IPlaybackService playback,
        IFavoriteStore favorites,
        IFileReveal reveal,
        IDialogService dialogs,
        HymnLibraryScanner scanner,
        string musicRoot,
        string? legacyFolder,
        IReadOnlyList<string> configuredFolders)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _favorites = favorites ?? throw new ArgumentNullException(nameof(favorites));
        _reveal = reveal ?? throw new ArgumentNullException(nameof(reveal));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _paths = MediaPathComparer.ForCurrentSystem();
        _musicRoot = musicRoot;
        _legacyFolder = legacyFolder;
        _configuredFolders = configuredFolders ?? Array.Empty<string>();

        var hymnsPath = new HymnLibraryLocation().Resolve(_musicRoot, _legacyFolder, _ => true);
        var hymns = MarkFavorites(_scanner.Scan(new[] { hymnsPath }));
        Tabs.Add(new LibraryTab(HymnsTitle, hymnsPath, hymns, canClose: false));
        _favoritesTab = new LibraryTab(FavoritesTitle, folder: null, hymns.Where(file => file.IsFavorite), canClose: false);
        Tabs.Add(_favoritesTab);
        SelectedTab = Tabs[0];
    }

    /// <summary>
    /// Gets the open tabs. Hymns and favorites stay. Added folders can close.
    /// </summary>
    public ObservableCollection<LibraryTab> Tabs { get; } = new();

    /// <summary>
    /// Gets the rows of the selected tab after the search filter.
    /// </summary>
    public ObservableCollection<MediaFile> Visible { get; } = new();

    /// <summary>
    /// Gets or sets the search text for the current tab.
    /// </summary>
    [ObservableProperty]
    private string _search = string.Empty;

    /// <summary>
    /// Gets or sets the current tab.
    /// </summary>
    [ObservableProperty]
    private LibraryTab? _selectedTab;

    /// <summary>
    /// Opens the next configured folder that is not already a tab.
    /// </summary>
    [RelayCommand]
    private void AddTab()
    {
        var folder = _configuredFolders.FirstOrDefault(candidate => !IsOpen(candidate));
        if (string.IsNullOrWhiteSpace(folder))
            return;

        var files = MarkFavorites(_scanner.Scan(new[] { folder }));
        Tabs.Add(new LibraryTab(Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), folder, files, canClose: true));
        RebuildFavorites();
    }

    /// <summary>
    /// Closes an added folder tab. Hymns and favorites stay open.
    /// </summary>
    /// <param name="tab">The tab to close.</param>
    [RelayCommand]
    private void CloseTab(LibraryTab? tab)
    {
        if (tab is null || !tab.CanClose)
            return;

        if (ReferenceEquals(SelectedTab, tab))
            SelectedTab = Tabs[0];

        Tabs.Remove(tab);
        RebuildFavorites();
        RefreshVisible();
    }

    /// <summary>
    /// Shows the favorites tab.
    /// </summary>
    [RelayCommand]
    private void SelectFavorites() => SelectedTab = _favoritesTab;

    /// <summary>
    /// Plays a row. A missing file is reported and does not throw.
    /// </summary>
    /// <param name="file">The row to play.</param>
    [RelayCommand]
    private async Task Play(MediaFile? file)
    {
        if (string.IsNullOrWhiteSpace(file?.FilePath))
            return;

        if (!File.Exists(file.FilePath))
        {
            file.IsMissing = true;
            await _dialogs.ShowErrorAsync("The file is missing.", "Missing file");
            return;
        }

        await _playback.PlayAsync(file.FilePath);
    }

    /// <summary>
    /// Asks the file manager for a file, or for the folder when the path is a directory.
    /// </summary>
    /// <param name="path">The file or folder.</param>
    [RelayCommand]
    private void RevealItem(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        if (Directory.Exists(path) || File.Exists(path))
        {
            _reveal.Reveal(path);
            return;
        }

        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder))
            _reveal.Reveal(folder);
    }

    /// <summary>
    /// Opens the hymns folder from story 7 in the file manager.
    /// </summary>
    [RelayCommand]
    private void OpenHymnsFolder()
    {
        var path = new HymnLibraryLocation().Resolve(_musicRoot, _legacyFolder, _ => true);
        _reveal.Reveal(path);
    }

    /// <summary>
    /// Marks or clears a favorite and updates the favorites tab.
    /// </summary>
    /// <param name="file">The row to toggle.</param>
    [RelayCommand]
    private void ToggleFavorite(MediaFile? file)
    {
        if (string.IsNullOrWhiteSpace(file?.FilePath))
            return;

        if (_favorites.Contains(file.FilePath))
        {
            _favorites.Remove(file.FilePath);
            file.IsFavorite = false;
        }
        else
        {
            _favorites.Add(file.FilePath);
            file.IsFavorite = true;
        }

        RebuildFavorites();
        RefreshVisible();
    }

    partial void OnSearchChanged(string value) => RefreshVisible();

    partial void OnSelectedTabChanged(LibraryTab? value) => RefreshVisible();

    private List<MediaFile> MarkFavorites(IReadOnlyList<MediaFile> files)
    {
        var copy = new List<MediaFile>(files.Count);
        foreach (var file in files)
        {
            file.IsFavorite = file.FilePath is not null && _favorites.Contains(file.FilePath);
            copy.Add(file);
        }

        return copy;
    }

    private void RebuildFavorites()
    {
        _favoritesTab.Files.Clear();
        var seen = new HashSet<string>(_paths);
        foreach (var tab in Tabs)
        {
            if (ReferenceEquals(tab, _favoritesTab))
                continue;

            foreach (var file in tab.Files)
            {
                file.IsFavorite = file.FilePath is not null && _favorites.Contains(file.FilePath);
                if (!file.IsFavorite || file.FilePath is null || !seen.Add(file.FilePath))
                    continue;

                _favoritesTab.Files.Add(file);
            }
        }
    }

    private void RefreshVisible()
    {
        Visible.Clear();
        if (SelectedTab is null)
            return;

        foreach (var file in SelectedTab.Files)
        {
            if (string.IsNullOrWhiteSpace(Search)
                || (file.Name ?? string.Empty).Contains(Search, StringComparison.OrdinalIgnoreCase))
            {
                Visible.Add(file);
            }
        }
    }

    private bool IsOpen(string folder) =>
        Tabs.Any(tab => tab.Folder is not null && _paths.Equals(tab.Folder, folder));
}
