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
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.App.ViewModels;

/// <summary>
/// The playlist panel. Play, reorder, remove, and clear go through the session.
/// </summary>
public partial class PlaylistViewModel : ObservableObject
{
    private readonly PlaylistSession _session;
    private readonly IPlaybackService _playback;
    private readonly IDialogService _dialogs;

    /// <summary>
    /// Creates the panel.
    /// </summary>
    /// <param name="session">The in-memory playlist.</param>
    /// <param name="playback">Plays the row the operator opens.</param>
    /// <param name="dialogs">Confirms a clear when the session has rows.</param>
    public PlaylistViewModel(PlaylistSession session, IPlaybackService playback, IDialogService dialogs)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        Reload();
    }

    /// <summary>
    /// Gets the session the panel edits.
    /// </summary>
    public PlaylistSession Session => _session;

    /// <summary>
    /// Gets the rows in playlist order.
    /// </summary>
    public ObservableCollection<PlaylistItem> Items { get; } = new();

    /// <summary>
    /// Adds <paramref name="file"/> at the end.
    /// </summary>
    /// <param name="file">The media file.</param>
    public void Add(MediaFile file)
    {
        _session.Insert(file);
        Reload();
    }

    /// <summary>
    /// Plays the row. A double-click in the view calls this command.
    /// </summary>
    /// <param name="item">The row to play.</param>
    [RelayCommand]
    private async Task Play(PlaylistItem? item)
    {
        if (item is null)
            return;

        _session.Select(item.Index - 1);
        Reload();
        if (!string.IsNullOrWhiteSpace(item.Path))
            await _playback.PlayAsync(item.Path);
    }

    /// <summary>
    /// Moves the row at <paramref name="fromIndex"/> to <paramref name="toIndex"/>.
    /// </summary>
    /// <param name="fromIndex">The current zero-based position.</param>
    /// <param name="toIndex">The new zero-based position.</param>
    public void Drop(int fromIndex, int toIndex)
    {
        _session.Move(fromIndex, toIndex);
        Reload();
    }

    /// <summary>
    /// Removes the row at <paramref name="index"/>.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    public void Remove(int index)
    {
        _session.RemoveAt(index);
        Reload();
    }

    /// <summary>
    /// Clears the session after the operator accepts. An empty session does not ask.
    /// </summary>
    [RelayCommand]
    private async Task Clear()
    {
        if (_session.Items.Count == 0)
            return;

        var answer = await _dialogs.ConfirmAsync("Clear the playlist?", "Clear playlist");
        if (answer != DialogOutcome.Accept)
            return;

        _session.Clear();
        Reload();
    }

    /// <summary>
    /// Rebuilds the rows from the session.
    /// </summary>
    public void Refresh() => Reload();

    private void Reload()
    {
        Items.Clear();
        foreach (var entry in _session.Items)
            Items.Add(new PlaylistItem(entry));
    }
}
