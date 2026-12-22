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
using System.ComponentModel;
using Adoracion.Core.Drives;
using Adoracion.Core.Media;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One library tab: the hymns folder, favorites, a flash drive, or an added folder.
/// </summary>
public sealed class LibraryTab : INotifyPropertyChanged
{
    private string _displayTitle;
    private string? _folder;
    private bool _isLoading;
    private bool _isLoaded;

    /// <summary>
    /// Creates a tab.
    /// </summary>
    /// <param name="title">The label the operator sees.</param>
    /// <param name="folder">The folder this tab lists, or null for favorites.</param>
    /// <param name="files">The rows in this tab.</param>
    /// <param name="canClose">False for the hymns folder and the favorites tab.</param>
    public LibraryTab(string title, string? folder, IEnumerable<MediaFile> files, bool canClose)
    {
        Title = title;
        _displayTitle = title;
        _folder = folder;
        CanClose = canClose;
        Files = new List<MediaFile>(files);
    }

    /// <summary>
    /// Gets or sets the label shown on the tab. It can be a translation of <see cref="Title"/>.
    /// </summary>
    public string DisplayTitle
    {
        get => _displayTitle;
        set
        {
            if (_displayTitle == value)
                return;

            _displayTitle = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayTitle)));
        }
    }

    /// <summary>
    /// Gets whether this tab is scanning its folder.
    /// </summary>
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (_isLoading == value)
                return;

            _isLoading = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoading)));
        }
    }

    /// <summary>
    /// Gets whether this tab has finished its first scan.
    /// </summary>
    public bool IsLoaded
    {
        get => _isLoaded;
        set
        {
            if (_isLoaded == value)
                return;

            _isLoaded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoaded)));
        }
    }

    /// <summary>
    /// Occurs when a bound property changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets the label.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets or sets the folder, or null for the favorites tab. The hymns tab changes this when the operator edits that path.
    /// </summary>
    public string? Folder
    {
        get => _folder;
        set
        {
            if (_folder == value)
                return;

            _folder = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Folder)));
        }
    }

    /// <summary>
    /// Gets the rows. The view model replaces the contents when favorites change.
    /// </summary>
    public List<MediaFile> Files { get; }

    /// <summary>
    /// Gets a value indicating whether the operator can close this tab.
    /// </summary>
    public bool CanClose { get; }

    /// <summary>
    /// Gets whether this tab is the USB tab, which shows an icon instead of a title.
    /// </summary>
    public bool IsUsb => Title == LibraryViewModel.UsbTitle;

    /// <summary>
    /// Gets whether this tab is the hymns folder. Only that tab opens the folder from a right-click.
    /// </summary>
    public bool IsHymns => Title == LibraryViewModel.HymnsTitle;

    /// <summary>
    /// Gets the volumes this USB tab can offer. Empty on every other tab.
    /// </summary>
    public IReadOnlyList<DriveVolume> DriveChoices { get; init; } = [];

    /// <summary>
    /// Gets the id of the volume this tab lists. Null on a tab that is not a drive.
    /// </summary>
    public string? SelectedDriveId { get; init; }

    /// <summary>
    /// Gets whether the USB tab offers a menu to pick among sticks.
    /// </summary>
    public bool HasDrivePicker => IsUsb && DriveChoices.Count > 1;
}
