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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Save and open dialog for a named playlist. A taken name blocks save. Open edits the stored list from the preview.
/// </summary>
public partial class PlaylistFileViewModel : ObservableObject
{
    private readonly IPlaylistStore _store;
    private readonly IDialogService _dialogs;
    private readonly Translations? _translations;
    private readonly HashSet<string> _knownNames = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppress;
    private bool _applyingFilter;
    private bool _filterQueued;
    private bool _finished;

    /// <summary>
    /// Creates the dialog.
    /// </summary>
    /// <param name="store">The saved playlists.</param>
    /// <param name="dialogs">Confirms a delete and reports a store failure.</param>
    /// <param name="translations">Window text. Tests omit it.</param>
    public PlaylistFileViewModel(IPlaylistStore store, IDialogService dialogs, Translations? translations = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _translations = translations;
        if (_translations is not null)
            _translations.LanguageChanged += (_, _) => RefreshText();
    }

    /// <summary>
    /// Occurs when the operator accepts or dismisses the dialog. The argument is true on accept.
    /// </summary>
    public event Action<bool>? Completed;

    /// <summary>
    /// Gets the items chosen by a successful open.
    /// </summary>
    public IReadOnlyList<MediaFile>? AcceptedItems { get; private set; }

    /// <summary>
    /// Gets whether the dialog is naming a new playlist.
    /// </summary>
    public bool IsSaveMode { get; private set; }

    /// <summary>
    /// Gets whether the dialog is choosing a saved playlist.
    /// </summary>
    public bool IsOpenMode { get; private set; }

    /// <summary>
    /// Gets whether the typed save name is already stored, ignoring case.
    /// </summary>
    public bool NameTaken => IsSaveMode && _knownNames.Contains(Name.Trim());

    /// <summary>
    /// Gets whether the primary button can run. Save needs a new name and at least one item. Open needs a selection.
    /// </summary>
    public bool CanAccept => IsSaveMode
        ? !string.IsNullOrWhiteSpace(Name) && Preview.Count > 0 && !NameTaken
        : SelectedName is not null;

    /// <summary>
    /// Gets whether delete can run. Open needs a selection.
    /// </summary>
    public bool CanDelete => IsOpenMode && SelectedName is not null;

    /// <summary>Gets the window title.</summary>
    public string TitleText => Text(IsSaveMode ? "Title_SavePlaylist" : "Title_OpenPlaylist", IsSaveMode ? "Save Playlist" : "Open Playlist");

    /// <summary>Gets the primary button text.</summary>
    public string AcceptText => Text(IsSaveMode ? "Button_Save" : "Button_Open", IsSaveMode ? "Save" : "Open");

    /// <summary>Gets the cancel button text.</summary>
    public string CancelText => Text("Button_Cancel", "Cancel");

    /// <summary>Gets the name field caption.</summary>
    public string NameLabel => Text("Label_PlaylistName", "Playlist Name:");

    /// <summary>Gets the preview caption.</summary>
    public string ItemsLabel => Text("Label_ItemsInPlaylist", "Items in Playlist:");

    /// <summary>Gets the save name placeholder.</summary>
    public string NamePlaceholder => Text("Placeholder_PlaylistName", "Playlist Name...");

    /// <summary>Gets the open list placeholder.</summary>
    public string SelectPlaceholder => Text("Placeholder_SelectPlaylist", "Select Playlist...");

    /// <summary>Gets the duplicate-name message.</summary>
    public string DuplicateText => Text("Error_PlaylistAlreadyExists", "A playlist with this name already exists. Please choose a different name.");

    /// <summary>Gets the delete tooltip.</summary>
    public string DeleteTip => Text("Tooltip_DeletePlaylist", "Delete the selected playlist");

    /// <summary>Gets the preview remove tooltip.</summary>
    public string RemoveTip => Text("Tooltip_RemovePlaylistItem", "Remove this item from the playlist");

    /// <summary>
    /// Gets or sets the name typed for save.
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// Gets or sets the text that filters the open list.
    /// </summary>
    [ObservableProperty]
    private string _filterText = string.Empty;

    /// <summary>
    /// Gets or sets the playlist selected for open.
    /// </summary>
    [ObservableProperty]
    private string? _selectedName;

    /// <summary>
    /// Gets the saved names.
    /// </summary>
    public ObservableCollection<string> Names { get; } = new();

    /// <summary>
    /// Gets the saved names that match <see cref="FilterText"/>.
    /// </summary>
    public ObservableCollection<string> FilteredNames { get; } = new();

    /// <summary>
    /// Gets the items shown before save or open.
    /// </summary>
    public ObservableCollection<PlaylistPreviewItem> Preview { get; } = new();

    /// <summary>
    /// Prepares save for <paramref name="items"/>. An empty list still opens the rules, and the button stays off.
    /// </summary>
    /// <param name="items">The current playlist, in order.</param>
    public void BeginSave(IReadOnlyList<MediaFile> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _finished = false;
        IsSaveMode = true;
        IsOpenMode = false;
        AcceptedItems = null;
        SetName(string.Empty);
        SetFilter(string.Empty);
        SetSelection(null);
        Preview.Clear();
        foreach (var file in items)
            Preview.Add(new PlaylistPreviewItem(Copy(file)));

        RememberNames();
        AnnounceMode();
    }

    /// <summary>
    /// Prepares open. The list starts with every saved name and an empty preview.
    /// </summary>
    public void BeginOpen()
    {
        _finished = false;
        IsSaveMode = false;
        IsOpenMode = true;
        AcceptedItems = null;
        SetName(string.Empty);
        SetFilter(string.Empty);
        SetSelection(null);
        Preview.Clear();
        RefreshNames();
        AnnounceMode();
    }

    /// <summary>
    /// Clears the save name.
    /// </summary>
    [RelayCommand]
    private void ClearName() => Name = string.Empty;

    /// <summary>
    /// Drops a preview row. In open mode the stored playlist is updated immediately, and an empty playlist is deleted.
    /// </summary>
    /// <param name="item">The row to drop.</param>
    [RelayCommand]
    private async Task RemovePreview(PlaylistPreviewItem? item)
    {
        if (item is null || !Preview.Remove(item))
            return;

        RefreshCommands();
        if (!IsOpenMode || string.IsNullOrWhiteSpace(SelectedName))
            return;

        var name = SelectedName;
        try
        {
            if (Preview.Count == 0)
            {
                _store.Delete(name);
                RefreshNames();
                SelectedName = null;
            }
            else
            {
                _store.Save(name, Preview.Select(row => row.File).ToArray());
            }
        }
        catch (Exception)
        {
            await ShowSaveErrorAsync();
        }
    }

    /// <summary>
    /// Asks, then deletes the selected playlist and clears the preview.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task Delete()
    {
        var name = SelectedName;
        if (string.IsNullOrWhiteSpace(name))
            return;

        var question = $"{Text("Msg_ConfirmDeletePlaylist", "Are you sure you want to delete the playlist")} '{name}'?";
        var answer = await _dialogs.ConfirmAsync(question, Text("Title_Confirm", "Confirm"));
        if (answer != DialogOutcome.Accept)
            return;

        try
        {
            _store.Delete(name);
            RefreshNames();
            Preview.Clear();
            SelectedName = null;
        }
        catch (Exception)
        {
            await _dialogs.ShowErrorAsync(
                Text("Error_DeletePlaylistFailed", "Failed to delete playlist."),
                Text("Error_Title", "Error"));
        }
    }

    /// <summary>
    /// Saves the preview under a new name, or accepts the open preview. A taken name and a store failure stay on the dialog.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAccept))]
    private async Task Accept()
    {
        if (!await TryAcceptAsync())
            return;

        Finish(true);
    }

    /// <summary>
    /// Dismisses the dialog. Nothing is saved and an open selection is left unused.
    /// </summary>
    [RelayCommand]
    private void Cancel() => Finish(false);

    /// <summary>
    /// Runs the accept command and returns whether the dialog closed.
    /// </summary>
    /// <returns>True when the operator's choice was stored or selected.</returns>
    public async Task<bool> AcceptAsync()
    {
        if (!await TryAcceptAsync())
            return false;

        Finish(true);
        return true;
    }

    private void Finish(bool accepted)
    {
        // Escape clicks every cancel button. The first one closes the window.
        if (_finished)
            return;

        _finished = true;
        Completed?.Invoke(accepted);
    }

    private async Task<bool> TryAcceptAsync()
    {
        if (!CanAccept)
            return false;

        if (IsSaveMode)
        {
            try
            {
                _store.Save(Name.Trim(), Preview.Select(row => row.File).ToArray());
            }
            catch (Exception)
            {
                await ShowSaveErrorAsync();
                return false;
            }

            return true;
        }

        AcceptedItems = Preview.Select(row => row.File).ToArray();
        return true;
    }

    private async Task ShowSaveErrorAsync() =>
        await _dialogs.ShowErrorAsync(
            Text("Error_SavePlaylistFailed", "Failed to save playlist to database."),
            Text("Error_Title", "Error"));

    private void RememberNames()
    {
        _knownNames.Clear();
        foreach (var name in _store.ListNames())
        {
            if (!string.IsNullOrWhiteSpace(name))
                _knownNames.Add(name);
        }
    }

    private void RefreshNames()
    {
        var selected = SelectedName;
        Names.Clear();
        foreach (var name in _store.ListNames())
            Names.Add(name);

        if (selected is not null && !Names.Contains(selected))
            SetSelection(null);

        RefreshFilter();
        RefreshCommands();
    }

    private void RefreshFilter()
    {
        // The editable combo selects a row while it applies typed text. Rebuilding the list in that
        // callback throws and the window stops accepting keystrokes, so the rebuild waits until it returns.
        var context = SynchronizationContext.Current;
        if (context is not null)
        {
            if (_filterQueued)
                return;

            _filterQueued = true;
            context.Post(_ =>
            {
                _filterQueued = false;
                ApplyFilter();
            }, null);
            return;
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (_applyingFilter)
            return;

        var typed = FilterText;
        var filter = typed.Trim();
        var next = string.IsNullOrEmpty(filter)
            ? Names.ToArray()
            : Names.Where(name => name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (FilteredNames.Count == next.Length && FilteredNames.SequenceEqual(next))
            return;

        var keep = SelectedName;
        _applyingFilter = true;
        try
        {
            FilteredNames.Clear();
            foreach (var name in next)
                FilteredNames.Add(name);
        }
        finally
        {
            _applyingFilter = false;
        }

        // Clearing the rows makes the combo drop the text it was matching. Put that text back.
        if (!string.Equals(FilterText, typed, StringComparison.Ordinal))
        {
            _suppress = true;
            FilterText = typed;
            _suppress = false;
        }

        // Clearing the rows drops the selection. Putting the name back skips the change that fills the preview.
        if (keep is not null && FilteredNames.Contains(keep) && SelectedName != keep)
        {
            SetSelection(keep);
            LoadSelection();
        }
    }

    private void LoadSelection()
    {
        Preview.Clear();
        if (string.IsNullOrWhiteSpace(SelectedName))
            return;

        foreach (var file in _store.Load(SelectedName))
            Preview.Add(new PlaylistPreviewItem(Copy(file)));
    }

    private void AnnounceMode()
    {
        OnPropertyChanged(nameof(IsSaveMode));
        OnPropertyChanged(nameof(IsOpenMode));
        RefreshText();
        RefreshCommands();
    }

    private void RefreshText()
    {
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(AcceptText));
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(NameLabel));
        OnPropertyChanged(nameof(ItemsLabel));
        OnPropertyChanged(nameof(NamePlaceholder));
        OnPropertyChanged(nameof(SelectPlaceholder));
        OnPropertyChanged(nameof(DuplicateText));
        OnPropertyChanged(nameof(DeleteTip));
        OnPropertyChanged(nameof(RemoveTip));
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(NameTaken));
        OnPropertyChanged(nameof(CanAccept));
        OnPropertyChanged(nameof(CanDelete));
        AcceptCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNameChanged(string value) => RefreshCommands();

    partial void OnFilterTextChanged(string value)
    {
        if (_suppress || _applyingFilter)
            return;

        RefreshFilter();
    }

    partial void OnSelectedNameChanged(string? value)
    {
        if (_suppress)
            return;

        if (value is not null && !string.Equals(FilterText, value, StringComparison.Ordinal))
            SetFilter(value);

        LoadSelection();
        RefreshCommands();
    }

    private void SetName(string value)
    {
        _suppress = true;
        Name = value;
        _suppress = false;
    }

    private void SetFilter(string value)
    {
        _suppress = true;
        FilterText = value;
        _suppress = false;
        RefreshFilter();
    }

    private void SetSelection(string? value)
    {
        _suppress = true;
        SelectedName = value;
        _suppress = false;
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private static MediaFile Copy(MediaFile file) => new()
    {
        Name = file.Name,
        FilePath = file.FilePath,
        Duration = file.Duration,
        Type = file.Type,
        IsFavorite = file.IsFavorite,
        IsMissing = file.IsMissing
    };
}
