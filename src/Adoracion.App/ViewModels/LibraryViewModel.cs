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
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Drives;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Library tabs, search, favorites, play, and reveal. The USB tab is present only while a flash drive is connected. More than one stick adds a picker on that tab. The hymns tab lists the hymns folder. Each saved media folder is its own tab. A tab scans its folder when it is focused. It does not reference Avalonia.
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

    /// <summary>
    /// Gets the title of the USB tab.
    /// </summary>
    public const string UsbTitle = "USB";

    private readonly IPlaybackService _playback;
    private readonly IFavoriteStore _favorites;
    private readonly IFileReveal _reveal;
    private readonly IDialogService _dialogs;
    private readonly HymnLibraryScanner _scanner;
    private readonly MediaPathComparer _paths;
    private readonly string _musicRoot;
    private readonly string? _legacyFolder;
    private readonly LibraryTab _favoritesTab;
    private readonly Translations? _translations;
    private readonly DriveList? _drives;
    private readonly IUiScheduler _scheduler;
    private readonly Dictionary<LibraryTab, TaskCompletionSource> _loads = new();
    private readonly Dictionary<LibraryTab, int> _loadGenerations = new();
    private LibraryTab? _usbTab;
    private bool _drivePresent;
    private bool _acceptDriveArrival;

    /// <summary>
    /// Creates the library tabs. The focused tab scans after this returns.
    /// </summary>
    /// <param name="playback">Plays a chosen row.</param>
    /// <param name="favorites">Persists the favorite flag.</param>
    /// <param name="reveal">Opens a file or folder in the file manager.</param>
    /// <param name="dialogs">Reports a missing file.</param>
    /// <param name="scanner">Lists media in a folder.</param>
    /// <param name="musicRoot">The user's Music directory. Tests pass a temporary root.</param>
    /// <param name="legacyFolder">The legacy Hymns folder, or null.</param>
    /// <param name="configuredFolders">Kept for callers. The add-tab button opens settings instead of these folders.</param>
    /// <param name="translations">Tab and search text. Tests omit it.</param>
    /// <param name="mediaFolders">Extra folders from settings. Each one that exists opens its own tab. Those files stay off the hymns tab.</param>
    /// <param name="drives">External volumes. Tests pass a snapshot. Null leaves the USB tab hidden.</param>
    /// <param name="scheduler">Posts a finished scan onto the operator thread. Tests omit it.</param>
    /// <param name="hymnsFolder">The hymns folder to list. Tests omit it and the default library path is used.</param>
    public LibraryViewModel(
        IPlaybackService playback,
        IFavoriteStore favorites,
        IFileReveal reveal,
        IDialogService dialogs,
        HymnLibraryScanner scanner,
        string musicRoot,
        string? legacyFolder,
        IReadOnlyList<string> configuredFolders,
        Translations? translations = null,
        IReadOnlyList<string>? mediaFolders = null,
        IDriveSource? drives = null,
        IUiScheduler? scheduler = null,
        string? hymnsFolder = null)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _favorites = favorites ?? throw new ArgumentNullException(nameof(favorites));
        _reveal = reveal ?? throw new ArgumentNullException(nameof(reveal));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _paths = MediaPathComparer.ForCurrentSystem();
        _musicRoot = musicRoot;
        _legacyFolder = legacyFolder;
        _ = configuredFolders;
        _translations = translations;
        _drives = drives is null ? null : new DriveList(drives);
        _scheduler = scheduler ?? new ImmediateScheduler();

        var hymnsPath = string.IsNullOrWhiteSpace(hymnsFolder)
            ? new HymnLibraryLocation().Resolve(_musicRoot, _legacyFolder, _ => true)
            : hymnsFolder;
        var customFolders = DistinctCustomFolders(mediaFolders, hymnsPath);
        Tabs.Add(new LibraryTab(HymnsTitle, hymnsPath, Array.Empty<MediaFile>(), canClose: false)
        {
            DisplayTitle = Text("Tab_Hymns", HymnsTitle)
        });
        _favoritesTab = new LibraryTab(FavoritesTitle, folder: null, Array.Empty<MediaFile>(), canClose: false)
        {
            DisplayTitle = Text("Tab_Favorites", FavoritesTitle),
            IsLoaded = true
        };
        Tabs.Add(_favoritesTab);
        ApplyDrive(ReadVolume(), selectOnArrival: false);
        foreach (var folder in customFolders)
        {
            if (DirectoryExists(folder))
                OpenFolderTab(folder, refreshFavorites: false);
        }

        _acceptDriveArrival = true;
        RebuildFavorites();
        SelectedTab = Tabs[0];
        // The catalog keeps this listen for the life of the library.
        _ = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>
    /// Starts a scan for <paramref name="tab"/> if it has not loaded yet. The phone library list calls this so a tab the operator has not opened still publishes its files.
    /// </summary>
    /// <param name="tab">The tab to scan.</param>
    public void EnsureLoaded(LibraryTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        StartLoad(tab);
    }

    /// <summary>
    /// Completes when the focused tab has finished scanning.
    /// </summary>
    public Task WhenSelectedTabLoadedAsync()
    {
        if (SelectedTab is null || SelectedTab.IsLoaded)
            return Task.CompletedTask;

        StartLoad(SelectedTab);
        return LoadState(SelectedTab).Task;
    }

    /// <summary>
    /// Waits until the focused tab has finished scanning. Tests call this after construction and after a tab change.
    /// </summary>
    public void WaitForSelectedTab()
    {
        var end = Environment.TickCount64 + 10_000;
        while (SelectedTab is { IsLoaded: false } or { IsLoading: true } && Environment.TickCount64 < end)
            Thread.Sleep(5);

        if (SelectedTab is { IsLoaded: false } or { IsLoading: true })
            throw new TimeoutException("The focused library tab did not finish loading.");
    }

    /// <summary>Gets the search box placeholder.</summary>
    public string SearchPlaceholder => Text("Placeholder_SearchLibrary", "Search library...");

    /// <summary>Gets the empty text for a folder tab.</summary>
    public string EmptyLibraryText => Text("Label_LibraryEmpty", "No media files found in this folder.");

    /// <summary>Gets the empty text for the favorites tab.</summary>
    public string EmptyFavoritesText => Text("Label_FavoritesEmpty", "Your favorites list is empty.");

    /// <summary>Gets whether the focused tab is scanning.</summary>
    public bool IsLoading => SelectedTab?.IsLoading == true;

    /// <summary>Gets the loading label shown while the focused tab scans.</summary>
    public string LoadingText => Text("Opening_Message", "Loading...");

    /// <summary>Gets whether the visible list has no rows.</summary>
    public bool IsEmpty => !IsLoading && Visible.Count == 0;

    /// <summary>Gets whether the empty-state panel is on screen.</summary>
    public bool ShowEmpty => IsEmpty;

    /// <summary>Gets whether the hymn rows are on screen.</summary>
    public bool ShowRows => !IsLoading && Visible.Count > 0;

    /// <summary>Gets the empty text for the selected tab.</summary>
    public string VisibleEmptyText =>
        ReferenceEquals(SelectedTab, _favoritesTab) ? EmptyFavoritesText : EmptyLibraryText;

    /// <summary>Gets whether the favorites tab is selected.</summary>
    public bool IsFavoritesSelected => ReferenceEquals(SelectedTab, _favoritesTab);

    /// <summary>Gets the add-to-playlist tooltip.</summary>
    public string AddToPlaylistTip => Text("Tooltip_AddToPlaylist", "Add to Playlist");

    /// <summary>Gets the right-click label for opening the hymns folder or a library file.</summary>
    public string OpenInExplorerLabel => Text("Menu_OpenInExplorer", "Open in Explorer");

    /// <summary>
    /// Receives a library row for the playlist. The operator window sets this.
    /// </summary>
    public Action<MediaFile>? Enqueue { get; set; }

    /// <summary>
    /// Appends or jumps to a library row and starts playback. The operator window sets this.
    /// </summary>
    public Func<MediaFile, Task>? PlayInPlaylist { get; set; }

    /// <summary>
    /// Runs after a favorite is removed so playlist stars can clear.
    /// </summary>
    public Action? FavoritesChanged { get; set; }

    /// <summary>
    /// Raised when tab contents change. The phone remote republishes its library list.
    /// </summary>
    public Action? LibraryChanged { get; set; }

    /// <summary>
    /// Clears the search box.
    /// </summary>
    [RelayCommand]
    private void ClearSearch() => Search = string.Empty;

    /// <summary>
    /// Sends the row to the playlist.
    /// </summary>
    /// <param name="file">The library row.</param>
    [RelayCommand]
    private void AddToPlaylist(MediaFile? file)
    {
        if (file is not null)
            Enqueue?.Invoke(file);
    }

    /// <summary>
    /// Gets the open tabs. Hymns and favorites stay. The USB tab is here only while a flash drive is connected.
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
    /// Runs when the add-tab button is pressed. The window opens Settings on the folders page.
    /// </summary>
    public Action? OpenFolderSettings { get; set; }

    /// <summary>
    /// Opens Settings on the media folders page. Extra folders are added there.
    /// </summary>
    [RelayCommand]
    private void AddTab() => OpenFolderSettings?.Invoke();

    /// <summary>
    /// Opens a tab for an extra media folder and selects it. Files in that folder stay off the hymns tab.
    /// </summary>
    /// <param name="folder">The folder the operator just added.</param>
    public void ShowMediaFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !DirectoryExists(folder))
            return;

        var hymns = Tabs.First(tab => tab.IsHymns);
        if (hymns.Folder is not null && _paths.Equals(hymns.Folder, folder))
        {
            SelectedTab = hymns;
            return;
        }

        var tab = OpenFolderTab(folder, refreshFavorites: false);
        if (IsNestedUnderHymns(folder))
            RescanHymns();
        else if (tab is { IsLoaded: true })
            RebuildFavorites();

        if (tab is not null)
            SelectedTab = tab;
    }

    /// <summary>
    /// Lists a new hymns folder. An extra tab for that same folder closes so the hymns tab is the one that remains.
    /// </summary>
    /// <param name="folder">The hymns folder the operator just saved.</param>
    public void RetargetHymns(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return;

        var hymns = Tabs.First(tab => tab.IsHymns);
        if (hymns.Folder is not null && _paths.Equals(hymns.Folder, folder))
            return;

        var previous = hymns.Folder;
        hymns.Folder = folder;
        var duplicate = Tabs.FirstOrDefault(candidate =>
            candidate.CanClose && candidate.Folder is not null && _paths.Equals(candidate.Folder, folder));
        if (duplicate is not null)
            CloseTab(duplicate);

        if (!string.IsNullOrWhiteSpace(previous))
            _scanner.Invalidate(previous);
        _scanner.Invalidate(folder);
        RescanHymns();
        RebuildFavorites();
        if (ReferenceEquals(SelectedTab, hymns))
            RefreshVisible();
    }

    /// <summary>
    /// Closes the tab for an extra media folder. A folder inside the hymns directory returns to the hymns list.
    /// </summary>
    /// <param name="folder">The folder the operator just removed.</param>
    public void HideMediaFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return;

        var tab = Tabs.FirstOrDefault(candidate =>
            candidate.CanClose && candidate.Folder is not null && _paths.Equals(candidate.Folder, folder));
        if (tab is not null)
            CloseTab(tab);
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

        var nested = tab.Folder is not null && IsNestedUnderHymns(tab.Folder);
        if (ReferenceEquals(SelectedTab, tab))
            SelectedTab = Tabs[0];

        Tabs.Remove(tab);
        ForgetLoad(tab);
        if (nested)
            RescanHymns();
        else
            RebuildFavorites();

        RefreshVisible();
    }

    /// <summary>
    /// Shows the favorites tab.
    /// </summary>
    [RelayCommand]
    private void SelectFavorites() => SelectedTab = _favoritesTab;

    /// <summary>
    /// Shows the USB tab while a flash drive is connected and removes it when the drive is gone.
    /// A drive that appears after startup selects that tab.
    /// </summary>
    public void RefreshDrives() => ApplyDrive(ReadVolume(), selectOnArrival: _acceptDriveArrival);

    /// <summary>
    /// Lists the chosen stick. The USB menu calls this when more than one volume is connected.
    /// </summary>
    /// <param name="id">The volume id to select.</param>
    [RelayCommand]
    private void SelectDrive(string? id)
    {
        if (_drives is null || string.IsNullOrWhiteSpace(id))
            return;

        if (ReadVolume() is null)
        {
            ApplyDrive(null, selectOnArrival: false);
            return;
        }

        if (_drives.Drives.Any(candidate => candidate.Id == id))
            _drives.SelectedId = id;

        ApplyDrive(CurrentVolume(), selectOnArrival: false);
        if (_usbTab is not null && _drives.SelectedId == id)
            SelectedTab = _usbTab;
    }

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

        if (PlayInPlaylist is not null)
        {
            await PlayInPlaylist(file);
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
    /// Opens the current hymns folder in the file manager.
    /// </summary>
    [RelayCommand]
    private void OpenHymnsFolder()
    {
        var hymns = Tabs.First(tab => tab.IsHymns);
        var path = string.IsNullOrWhiteSpace(hymns.Folder)
            ? new HymnLibraryLocation().Resolve(_musicRoot, _legacyFolder, _ => true)
            : hymns.Folder;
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
            _favorites.Remove(file.FilePath);
        else
            _favorites.Add(file.FilePath);

        PublishFavorites();
    }

    /// <summary>
    /// Removes a favorite. The file and any playlist row stay.
    /// </summary>
    /// <param name="file">The Favoritos row.</param>
    [RelayCommand]
    private void RemoveFavorite(MediaFile? file)
    {
        if (string.IsNullOrWhiteSpace(file?.FilePath) || !_favorites.Contains(file.FilePath))
            return;

        _favorites.Remove(file.FilePath);
        PublishFavorites();
    }

    /// <summary>
    /// Rebuilds the Favoritos tab from the store. A playlist star calls this.
    /// </summary>
    public void RefreshFavorites()
    {
        RebuildFavorites();
        RefreshVisible();
    }

    partial void OnSearchChanged(string value) => RefreshVisible();

    partial void OnSelectedTabChanged(LibraryTab? value)
    {
        RefreshVisible();
        OnPropertyChanged(nameof(VisibleEmptyText));
        OnPropertyChanged(nameof(IsFavoritesSelected));
        NotifyLoadState();
        if (value is not null)
            StartLoad(value);
    }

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

    private void PublishFavorites()
    {
        RebuildFavorites();
        RefreshVisible();
        FavoritesChanged?.Invoke();
    }

    private void RebuildFavorites()
    {
        var known = new Dictionary<string, MediaFile>(_paths);
        foreach (var tab in Tabs)
        {
            if (ReferenceEquals(tab, _favoritesTab))
                continue;

            foreach (var file in tab.Files)
            {
                file.IsFavorite = file.FilePath is not null && _favorites.Contains(file.FilePath);
                if (file.FilePath is null || !file.IsFavorite || known.ContainsKey(file.FilePath))
                    continue;

                known[file.FilePath] = file;
            }
        }

        _favoritesTab.Files.Clear();
        foreach (var path in _favorites.GetAll())
        {
            if (string.IsNullOrWhiteSpace(path))
                continue;

            if (!known.TryGetValue(path, out var file))
            {
                file = new MediaFile
                {
                    FilePath = path,
                    Name = Path.GetFileName(path),
                    Type = MediaClassifier.DetermineMediaType(path),
                    IsFavorite = true
                };
            }

            _favoritesTab.Files.Add(file);
        }

        LibraryChanged?.Invoke();
    }

    private void RefreshVisible()
    {
        Visible.Clear();
        if (SelectedTab is null)
        {
            OnPropertyChanged(nameof(IsEmpty));
            return;
        }

        if (!SelectedTab.IsLoading)
        {
            foreach (var file in SelectedTab.Files)
            {
                if (string.IsNullOrWhiteSpace(Search)
                    || (file.Name ?? string.Empty).Contains(Search, StringComparison.OrdinalIgnoreCase))
                {
                    Visible.Add(file);
                }
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowRows));
    }

    private bool IsOpen(string folder) =>
        Tabs.Any(tab => tab.Folder is not null && _paths.Equals(tab.Folder, folder));

    private LibraryTab? OpenFolderTab(string folder, bool refreshFavorites)
    {
        var existing = Tabs.FirstOrDefault(tab => tab.Folder is not null && _paths.Equals(tab.Folder, folder));
        if (existing is not null)
            return existing.CanClose ? existing : null;

        var tab = new LibraryTab(FolderTitle(folder), folder, Array.Empty<MediaFile>(), canClose: true);
        Tabs.Add(tab);
        if (refreshFavorites && ReferenceEquals(SelectedTab, tab))
            StartLoad(tab);

        return tab;
    }

    private List<string> DistinctCustomFolders(IReadOnlyList<string>? mediaFolders, string hymnsPath)
    {
        var customFolders = new List<string>();
        if (mediaFolders is null)
            return customFolders;

        foreach (var folder in mediaFolders)
        {
            if (string.IsNullOrWhiteSpace(folder) || _paths.Equals(folder, hymnsPath))
                continue;

            if (customFolders.Any(existing => _paths.Equals(existing, folder)))
                continue;

            customFolders.Add(folder);
        }

        return customFolders;
    }

    private List<MediaFile> ListHymns(string hymnsPath, IEnumerable<string> customFolders)
    {
        var custom = customFolders as IReadOnlyCollection<string> ?? customFolders.ToArray();
        var files = _scanner.Scan(new[] { hymnsPath });
        if (custom.Count == 0)
            return files.ToList();

        var kept = new List<MediaFile>(files.Count);
        foreach (var file in files)
        {
            if (file.FilePath is not null && BelongsToCustomFolder(file.FilePath, hymnsPath, custom))
                continue;

            kept.Add(file);
        }

        return kept;
    }

    private bool BelongsToCustomFolder(string filePath, string hymnsPath, IEnumerable<string> customFolders)
    {
        foreach (var folder in customFolders)
        {
            // The recursive hymns scan also finds files in a custom folder that sits inside it.
            if (!IsUnder(Path.Combine(folder, "item"), hymnsPath))
                continue;

            if (IsUnder(filePath, folder))
                return true;
        }

        return false;
    }

    private bool IsNestedUnderHymns(string folder)
    {
        var hymns = Tabs.First(tab => tab.IsHymns).Folder;
        if (string.IsNullOrWhiteSpace(hymns) || _paths.Equals(folder, hymns))
            return false;

        return IsUnder(Path.Combine(folder, "item"), hymns);
    }

    private bool IsUnder(string filePath, string folder)
    {
        var directory = Path.GetDirectoryName(filePath);
        var root = TrimDirectory(folder);
        while (!string.IsNullOrEmpty(directory))
        {
            if (_paths.Equals(TrimDirectory(directory), root))
                return true;

            var parent = Path.GetDirectoryName(directory);
            if (string.IsNullOrEmpty(parent) || _paths.Equals(parent, directory))
                return false;

            directory = parent;
        }

        return false;
    }

    private static string TrimDirectory(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private void RescanHymns()
    {
        var hymns = Tabs.First(tab => tab.IsHymns);
        if (string.IsNullOrWhiteSpace(hymns.Folder))
            return;

        if (!hymns.IsLoaded && !hymns.IsLoading)
            return;

        hymns.IsLoaded = false;
        hymns.IsLoading = false;
        hymns.Files.Clear();
        _loads.Remove(hymns);
        StartLoad(hymns);
    }

    private static string FolderTitle(string folder)
    {
        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.IsNullOrEmpty(name) ? folder : name;
    }

    private static bool DirectoryExists(string folder)
    {
        try
        {
            return Directory.Exists(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private DriveVolume? ReadVolume()
    {
        if (_drives is null)
            return null;

        try
        {
            _drives.Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return CurrentVolume();
    }

    private DriveVolume? CurrentVolume()
    {
        if (_drives is null || _drives.IsEmpty)
            return null;

        var selected = _drives.Drives.FirstOrDefault(volume => volume.Id == _drives.SelectedId) ?? _drives.Drives[0];
        _drives.SelectedId = selected.Id;
        return selected;
    }

    private void ApplyDrive(DriveVolume? volume, bool selectOnArrival)
    {
        if (volume is null)
        {
            RemoveUsbTab();
            _drivePresent = false;
            return;
        }

        var arrived = !_drivePresent;
        if (!UsbTabMatches(volume))
            ShowUsbTab(volume);

        _drivePresent = true;
        if (selectOnArrival && arrived)
            SelectedTab = _usbTab;
    }

    private bool UsbTabMatches(DriveVolume volume)
    {
        if (_usbTab is null || _drives is null || _usbTab.SelectedDriveId != volume.Id)
            return false;

        if (!_paths.Equals(_usbTab.Folder, volume.Root))
            return false;

        if (_usbTab.DriveChoices.Count != _drives.Drives.Count)
            return false;

        for (var index = 0; index < _drives.Drives.Count; index++)
        {
            var shown = _usbTab.DriveChoices[index];
            var live = _drives.Drives[index];
            if (shown.Id != live.Id || shown.Name != live.Name || !_paths.Equals(shown.Root, live.Root))
                return false;
        }

        return true;
    }

    private void ShowUsbTab(DriveVolume volume)
    {
        var wasSelected = _usbTab is not null && ReferenceEquals(SelectedTab, _usbTab);
        if (_usbTab is not null)
        {
            if (!string.IsNullOrEmpty(_usbTab.Folder) && !_paths.Equals(_usbTab.Folder, volume.Root))
                _scanner.Invalidate(_usbTab.Folder);

            ForgetLoad(_usbTab);
            Tabs.Remove(_usbTab);
        }

        if (!string.IsNullOrEmpty(volume.Root))
            _scanner.Invalidate(volume.Root);

        _usbTab = new LibraryTab(UsbTitle, volume.Root, Array.Empty<MediaFile>(), canClose: false)
        {
            DisplayTitle = Text("Tab_USB", UsbTitle),
            DriveChoices = _drives?.Drives ?? [],
            SelectedDriveId = volume.Id
        };
        var favoritesIndex = Tabs.IndexOf(_favoritesTab);
        Tabs.Insert(favoritesIndex + 1, _usbTab);
        if (wasSelected)
            SelectedTab = _usbTab;
        else
            RebuildFavorites();
    }

    private void RemoveUsbTab()
    {
        if (_usbTab is null)
            return;

        if (!string.IsNullOrEmpty(_usbTab.Folder))
            _scanner.Invalidate(_usbTab.Folder);

        if (ReferenceEquals(SelectedTab, _usbTab))
            SelectedTab = Tabs[0];

        ForgetLoad(_usbTab);
        Tabs.Remove(_usbTab);
        _usbTab = null;
        RebuildFavorites();
    }

    private void RefreshLabels()
    {
        foreach (var tab in Tabs)
        {
            if (tab.IsHymns)
                tab.DisplayTitle = Text("Tab_Hymns", HymnsTitle);
            else if (ReferenceEquals(tab, _favoritesTab))
                tab.DisplayTitle = Text("Tab_Favorites", FavoritesTitle);
            else if (tab.IsUsb)
                tab.DisplayTitle = Text("Tab_USB", UsbTitle);
        }

        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(EmptyLibraryText));
        OnPropertyChanged(nameof(EmptyFavoritesText));
        OnPropertyChanged(nameof(VisibleEmptyText));
        OnPropertyChanged(nameof(OpenInExplorerLabel));
        OnPropertyChanged(nameof(AddToPlaylistTip));
        OnPropertyChanged(nameof(LoadingText));
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private TaskCompletionSource LoadState(LibraryTab tab)
    {
        if (_loads.TryGetValue(tab, out var existing))
            return existing;

        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _loads[tab] = created;
        if (tab.IsLoaded)
            created.TrySetResult();

        return created;
    }

    private void StartLoad(LibraryTab tab)
    {
        if (tab.IsLoaded || tab.IsLoading)
            return;

        if (ReferenceEquals(tab, _favoritesTab) || string.IsNullOrWhiteSpace(tab.Folder))
        {
            tab.IsLoaded = true;
            LoadState(tab).TrySetResult();
            return;
        }

        tab.IsLoading = true;
        NotifyLoadState();
        if (ReferenceEquals(SelectedTab, tab))
            RefreshVisible();

        var generation = NextGeneration(tab);
        var folder = tab.Folder;
        var hymnsPath = Tabs.First(candidate => candidate.IsHymns).Folder;
        var custom = CustomFolders();
        var hymns = tab.IsHymns;
        _ = Task.Run(() => ScanTab(folder!, hymns, hymnsPath, custom))
            .ContinueWith(scan => _scheduler.Post(() => FinishLoad(tab, generation, scan)), TaskScheduler.Default);
    }

    private List<MediaFile> ScanTab(string folder, bool hymns, string? hymnsPath, IReadOnlyList<string> custom)
    {
        if (hymns && !string.IsNullOrWhiteSpace(hymnsPath))
            return ListHymns(hymnsPath, custom);

        return _scanner.Scan(new[] { folder }).ToList();
    }

    private void FinishLoad(LibraryTab tab, int generation, Task<List<MediaFile>> scan)
    {
        if (!Tabs.Contains(tab) || !_loadGenerations.TryGetValue(tab, out var current) || current != generation)
            return;

        tab.IsLoading = false;
        tab.Files.Clear();
        if (!scan.IsFaulted && !scan.IsCanceled)
            tab.Files.AddRange(MarkFavorites(scan.Result));

        RebuildFavorites();
        if (ReferenceEquals(SelectedTab, tab))
        {
            RefreshVisible();
            NotifyLoadState();
        }

        tab.IsLoaded = true;
        LoadState(tab).TrySetResult();
    }

    private int NextGeneration(LibraryTab tab)
    {
        var generation = _loadGenerations.TryGetValue(tab, out var current) ? current + 1 : 1;
        _loadGenerations[tab] = generation;
        return generation;
    }

    private void ForgetLoad(LibraryTab tab)
    {
        _loads.Remove(tab);
        _loadGenerations.Remove(tab);
    }

    private List<string> CustomFolders()
    {
        var custom = new List<string>();
        foreach (var tab in Tabs)
        {
            if (tab.CanClose && tab.Folder is not null)
                custom.Add(tab.Folder);
        }

        return custom;
    }

    private void NotifyLoadState()
    {
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowRows));
        OnPropertyChanged(nameof(LoadingText));
    }
}
