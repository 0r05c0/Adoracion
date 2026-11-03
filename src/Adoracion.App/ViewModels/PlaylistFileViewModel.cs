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
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Input;
using Adoracion.Core.Playlists;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Names, opens, and deletes saved playlists.
/// </summary>
public partial class PlaylistFileViewModel : ObservableObject
{
    private readonly PlaylistSession _session;
    private readonly IPlaylistStore _store;
    private readonly IDialogService _dialogs;
    private readonly Action _refreshPanel;

    /// <summary>
    /// Creates the dialog.
    /// </summary>
    /// <param name="session">The playlist being saved or replaced.</param>
    /// <param name="store">The saved playlists.</param>
    /// <param name="dialogs">Confirms a save over an existing name.</param>
    /// <param name="refreshPanel">Rebuilds the playlist panel after an open.</param>
    public PlaylistFileViewModel(
        PlaylistSession session,
        IPlaylistStore store,
        IDialogService dialogs,
        Action refreshPanel)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _refreshPanel = refreshPanel ?? throw new ArgumentNullException(nameof(refreshPanel));
        RefreshNames();
    }

    /// <summary>
    /// Gets or sets the name used by save and open.
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// Gets or sets the name selected in the list.
    /// </summary>
    [ObservableProperty]
    private string? _selectedName;

    /// <summary>
    /// Gets the saved names.
    /// </summary>
    public ObservableCollection<string> Names { get; } = new();

    /// <summary>
    /// Saves the session. An existing name asks for confirmation.
    /// </summary>
    [RelayCommand]
    private async Task Save()
    {
        var name = string.IsNullOrWhiteSpace(Name) ? SelectedName : Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (_store.Exists(name))
        {
            var answer = await _dialogs.ConfirmAsync($"Replace {name}?", "Save playlist");
            if (answer != DialogOutcome.Accept)
                return;
        }

        _store.Save(name, _session.Items.Select(entry => entry.File).ToArray());
        Name = name;
        RefreshNames();
    }

    /// <summary>
    /// Loads the selected playlist into the session in stored order.
    /// </summary>
    [RelayCommand]
    private Task Open()
    {
        var name = string.IsNullOrWhiteSpace(SelectedName) ? Name.Trim() : SelectedName;
        if (string.IsNullOrWhiteSpace(name))
            return Task.CompletedTask;

        var items = _store.Load(name);
        _session.ClearAll();
        foreach (var item in items)
            _session.Insert(item);

        Name = name;
        _refreshPanel();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Deletes the selected playlist and drops it from the list.
    /// </summary>
    [RelayCommand]
    private void Delete()
    {
        var name = string.IsNullOrWhiteSpace(SelectedName) ? Name.Trim() : SelectedName;
        if (string.IsNullOrWhiteSpace(name))
            return;

        _store.Delete(name);
        if (string.Equals(Name, name, StringComparison.Ordinal))
            Name = string.Empty;

        RefreshNames();
    }

    /// <summary>
    /// Runs Ctrl+S and Ctrl+O from the hotkey map.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    /// <returns>True when the key saved or opened a playlist.</returns>
    public async Task<bool> ApplyHotkeyAsync(OperatorKey key, OperatorModifiers modifiers)
    {
        var match = HotkeyMap.Find(key, modifiers);
        if (match?.Action == OperatorAction.SavePlaylist)
        {
            await Save();
            return true;
        }

        if (match?.Action == OperatorAction.OpenPlaylist)
        {
            await Open();
            return true;
        }

        return false;
    }

    private void RefreshNames()
    {
        Names.Clear();
        foreach (var name in _store.ListNames())
            Names.Add(name);

        if (SelectedName is not null && !Names.Contains(SelectedName))
            SelectedName = null;
    }
}
