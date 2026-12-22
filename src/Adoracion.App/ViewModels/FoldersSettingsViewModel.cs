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
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Library;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One folder row. The hymns folder cannot be deleted, and its path can be edited.
/// </summary>
public sealed class MediaFolderRow : INotifyPropertyChanged
{
    private string _path;
    private string _detail;
    private string _pathError = string.Empty;

    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="path">The full folder path.</param>
    /// <param name="canDelete">False for the hymns folder.</param>
    /// <param name="detail">The tracked-file line under the path.</param>
    public MediaFolderRow(string path, bool canDelete, string detail)
    {
        _path = path;
        CanDelete = canDelete;
        _detail = detail;
    }

    /// <summary>Gets or sets the full folder path. The hymns row is the one the operator can edit.</summary>
    public string Path
    {
        get => _path;
        set
        {
            var next = value ?? string.Empty;
            if (_path == next)
                return;

            _path = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Path)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    /// <summary>Gets the folder name shown on the library tab for this extra folder.</summary>
    public string Name
    {
        get
        {
            var trimmed = _path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
            var name = System.IO.Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? _path : name;
        }
    }

    /// <summary>Gets whether the row can be removed.</summary>
    public bool CanDelete { get; }

    /// <summary>Gets whether the path can be edited. Only the hymns row is editable.</summary>
    public bool CanEdit => !CanDelete;

    /// <summary>Gets the tracked-file line, such as "Tracked folder - 3 files".</summary>
    public string Detail => _detail;

    /// <summary>Gets the notice under the path when the typed hymns folder is not a folder.</summary>
    public string PathError => _pathError;

    /// <summary>Gets whether the path box should show the invalid-path border.</summary>
    public bool HasPathError => _pathError.Length > 0;

    /// <summary>
    /// Occurs when a bound property changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Replaces the tracked-file line after the language changes.
    /// </summary>
    /// <param name="detail">The line in the active language.</param>
    internal void SetDetail(string detail)
    {
        if (_detail == detail)
            return;

        _detail = detail;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail)));
    }

    /// <summary>
    /// Replaces the invalid-path notice.
    /// </summary>
    /// <param name="error">The notice, or an empty string when the path is a folder.</param>
    internal void SetPathError(string error)
    {
        var next = error ?? string.Empty;
        if (_pathError == next)
            return;

        _pathError = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PathError)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasPathError)));
    }
}

/// <summary>
/// The hymns folder plus up to three extra media folders.
/// </summary>
public partial class FoldersSettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Gets the most extra folders an operator can add. The hymns row is not counted.</summary>
    public const int MaxUserFolders = 3;

    /// <summary>Gets the English notice shown when a fourth extra folder is refused.</summary>
    public const string MaxFoldersMessage = "You can add a maximum of 3 media folders.";

    /// <summary>Gets the English notice shown when the typed path is not a folder.</summary>
    public const string InvalidFolderMessage = "That path is not a folder.";

    private readonly ISettingsStore _settings;
    private readonly IDialogService _dialogs;
    private readonly Translations? _translations;
    private readonly Func<Task<string?>>? _pickFolder;
    private readonly Action<string>? _folderAdded;
    private readonly Action<string>? _folderRemoved;
    private readonly Action<string>? _hymnsChanged;
    private readonly MediaPathComparer _paths;
    private readonly LanguageWatch _languageWatch;
    private string _hymnsPath;
    private bool _applyingHymnsPath;

    /// <summary>
    /// Creates the page and loads the saved extra folders.
    /// </summary>
    /// <param name="settings">Persists the extra folders.</param>
    /// <param name="dialogs">Refuses a fourth extra folder.</param>
    /// <param name="hymnsFolder">The hymns folder from story 7. This row cannot be deleted.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    /// <param name="pickFolder">Opens the folder picker when the draft box is empty. Tests omit it.</param>
    /// <param name="folderAdded">Runs with the stored path after an extra folder is saved. The library opens that tab.</param>
    /// <param name="folderRemoved">Runs with the path after an extra folder is removed. The library closes that tab.</param>
    /// <param name="hymnsChanged">Runs with the stored path after the hymns folder changes. The library rescans that tab.</param>
    public FoldersSettingsViewModel(
        ISettingsStore settings,
        IDialogService dialogs,
        string hymnsFolder,
        Translations? translations = null,
        Func<Task<string?>>? pickFolder = null,
        Action<string>? folderAdded = null,
        Action<string>? folderRemoved = null,
        Action<string>? hymnsChanged = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        if (string.IsNullOrWhiteSpace(hymnsFolder))
            throw new ArgumentException("The hymns folder is required.", nameof(hymnsFolder));

        _translations = translations;
        _pickFolder = pickFolder;
        _folderAdded = folderAdded;
        _folderRemoved = folderRemoved;
        _hymnsChanged = hymnsChanged;
        _paths = MediaPathComparer.ForCurrentSystem();
        _hymnsPath = ShownHymnsFolder(hymnsFolder);
        Folders = new ObservableCollection<MediaFolderRow> { Row(_hymnsPath, canDelete: false) };
        if (!IsFolder(_hymnsPath))
            Folders[0].SetPathError(InvalidMessage);
        foreach (var path in MediaFolderList.Read(_settings))
        {
            if (UserCount >= MaxUserFolders || Contains(path))
                continue;

            Folders.Add(Row(path, canDelete: true));
        }

        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Text("Section_MediaFolders_Title", "Media Folders");

    /// <summary>Gets the page description.</summary>
    public string Description => Text("Section_MediaFolders_Description", "Manage where Adoracion looks for your content.");

    /// <summary>Gets the add-button text.</summary>
    public string AddText => Text("Button_AddFolder", "Add Folder");

    /// <summary>Gets the remove-button text.</summary>
    public string RemoveText => Text("Button_RemoveFolder", "Remove");

    /// <summary>Gets the browse-button text for the hymns folder.</summary>
    public string BrowseText => Text("Button_ChangeHymnsFolder", "Change hymns folder");

    /// <summary>Gets the hymns card label. It uses the same text as the Hymns tab.</summary>
    public string HymnsLabel => Text("Tab_Hymns", "Hymns");

    /// <summary>Gets the notice shown when the extra-folder cap is reached.</summary>
    public string MaxFoldersTip => CanAdd ? string.Empty : MaxMessage;

    /// <summary>Gets whether another extra folder can be added.</summary>
    public bool CanAdd => UserCount < MaxUserFolders;

    /// <summary>Gets the hymns folder and the extra folders, in scan order.</summary>
    public IReadOnlyList<string> ScanRoots => Folders.Select(row => row.Path).ToArray();

    /// <summary>Gets the folder rows. The first row is the hymns folder.</summary>
    public ObservableCollection<MediaFolderRow> Folders { get; }

    /// <summary>Gets or sets the path typed into the add box.</summary>
    [ObservableProperty]
    private string _draftPath = string.Empty;

    /// <summary>Gets the notice under the add box when the typed path is not a folder.</summary>
    [ObservableProperty]
    private string _pathError = string.Empty;

    /// <summary>Gets whether the add box should show the invalid-path border.</summary>
    public bool HasPathError => PathError.Length > 0;

    /// <summary>
    /// Adds an extra folder. A fourth extra folder is refused with a dialog. A path that is not a folder is refused in the text box.
    /// </summary>
    /// <param name="path">The folder to add. The draft box is used when this is empty.</param>
    [RelayCommand]
    private async Task Add(string? path)
    {
        if (!CanAdd)
        {
            await _dialogs.AlertAsync(MaxMessage, Title);
            OnPropertyChanged(nameof(MaxFoldersTip));
            return;
        }

        var folder = string.IsNullOrWhiteSpace(path) ? DraftPath : path;
        if (string.IsNullOrWhiteSpace(folder) && _pickFolder is not null)
            folder = await _pickFolder() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(folder))
            return;

        if (!TryNormalizeFolder(folder, out var fullPath))
        {
            PathError = InvalidMessage;
            return;
        }

        if (Contains(fullPath))
            return;

        Folders.Add(Row(fullPath, canDelete: true));
        DraftPath = string.Empty;
        PathError = string.Empty;
        Persist();
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(MaxFoldersTip));
        _folderAdded?.Invoke(fullPath);
    }

    /// <summary>
    /// Removes an extra folder. The hymns row stays.
    /// </summary>
    /// <param name="row">The row to remove.</param>
    [RelayCommand]
    private void Remove(MediaFolderRow? row)
    {
        if (row is null || !row.CanDelete || !Folders.Remove(row))
            return;

        Persist();
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(MaxFoldersTip));
        _folderRemoved?.Invoke(row.Path);
    }

    /// <summary>
    /// Opens the folder picker and stores the chosen hymns folder. The hymns row stays.
    /// </summary>
    [RelayCommand]
    private async Task BrowseHymns()
    {
        if (_pickFolder is null)
            return;

        var folder = await _pickFolder();
        if (string.IsNullOrWhiteSpace(folder))
            return;

        Folders[0].Path = folder;
        ApplyHymnsPath();
    }

    /// <summary>
    /// Saves the hymns path after the operator finishes editing it. An invalid path stays on the row and is not stored.
    /// </summary>
    [RelayCommand]
    private void ApplyHymns() => ApplyHymnsPath();

    private MediaFolderRow Row(string path, bool canDelete) =>
        new(path, canDelete, DetailFor(path));

    private static int CountMedia(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                return 0;

            return Directory.EnumerateFiles(path).Count(file => MediaClassifier.DetermineMediaType(file) != MediaType.Unknown);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    partial void OnDraftPathChanged(string value) =>
        PathError = string.IsNullOrWhiteSpace(value) || IsFolder(value) ? string.Empty : InvalidMessage;

    partial void OnPathErrorChanged(string value) => OnPropertyChanged(nameof(HasPathError));

    private bool IsFolder(string path) => TryNormalizeFolder(path, out _);

    private static bool TryNormalizeFolder(string path, out string fullPath)
    {
        fullPath = string.Empty;
        var trimmed = path.Trim();
        if (trimmed.Length == 0 || trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;

        try
        {
            fullPath = Path.GetFullPath(trimmed);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }

        try
        {
            return Directory.Exists(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private int UserCount => Folders.Count(row => row.CanDelete);

    private bool Contains(string path) => Folders.Any(row => _paths.Equals(row.Path, path));

    private void Persist() =>
        MediaFolderList.Write(_settings, Folders.Where(row => row.CanDelete).Select(row => row.Path).ToArray());

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        foreach (var row in Folders)
            row.SetDetail(DetailFor(row.Path));

        if (PathError.Length > 0)
            PathError = InvalidMessage;

        if (Folders[0].HasPathError)
            Folders[0].SetPathError(InvalidMessage);

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(AddText));
        OnPropertyChanged(nameof(RemoveText));
        OnPropertyChanged(nameof(BrowseText));
        OnPropertyChanged(nameof(HymnsLabel));
        OnPropertyChanged(nameof(MaxFoldersTip));
    }

    private string ShownHymnsFolder(string hymnsFolder)
    {
        var saved = _settings.GetSetting(SettingKeys.HymnsFolder, string.Empty);
        return string.IsNullOrWhiteSpace(saved) ? hymnsFolder : saved.Trim();
    }

    private void ApplyHymnsPath()
    {
        if (_applyingHymnsPath)
            return;

        var row = Folders[0];
        if (!TryNormalizeFolder(row.Path, out var fullPath))
        {
            row.SetPathError(InvalidMessage);
            return;
        }

        row.SetPathError(string.Empty);
        if (_paths.Equals(fullPath, _hymnsPath))
            return;

        _applyingHymnsPath = true;
        row.Path = fullPath;
        _applyingHymnsPath = false;
        _hymnsPath = fullPath;
        row.SetDetail(DetailFor(fullPath));
        _settings.SetSetting(SettingKeys.HymnsFolder, fullPath);

        var duplicate = Folders.Skip(1).FirstOrDefault(candidate => _paths.Equals(candidate.Path, fullPath));
        if (duplicate is not null)
            Remove(duplicate);

        _hymnsChanged?.Invoke(fullPath);
    }

    private string MaxMessage => Text("Tooltip_MaxFoldersReached", MaxFoldersMessage);

    private string InvalidMessage => Text("Error_InvalidMediaFolder", InvalidFolderMessage);

    private string DetailFor(string path) =>
        Text("Label_TrackedFolder_Prefix", "Tracked folder - ") + CountMedia(path) + Text("Label_Files_Suffix", " files");

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;
}
