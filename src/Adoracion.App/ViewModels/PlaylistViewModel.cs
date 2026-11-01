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
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// The playlist panel. Play, reorder, remove, and clear go through the session.
/// </summary>
public partial class PlaylistViewModel : ObservableObject
{
    private readonly PlaylistSession _session;
    private readonly IPlaybackService _playback;
    private readonly IDialogService _dialogs;
    private readonly ISettingsStore? _settings;
    private readonly Translations? _translations;

    /// <summary>
    /// Creates the panel.
    /// </summary>
    /// <param name="session">The in-memory playlist.</param>
    /// <param name="playback">Plays the row the operator opens.</param>
    /// <param name="dialogs">Confirms a clear when the session has rows.</param>
    /// <param name="settings">Stores the crossfade switch. Tests omit it.</param>
    /// <param name="store">Saved playlists for the open and save buttons. Tests omit it.</param>
    /// <param name="translations">Button and column text. Tests omit it.</param>
    public PlaylistViewModel(
        PlaylistSession session,
        IPlaybackService playback,
        IDialogService dialogs,
        ISettingsStore? settings = null,
        IPlaylistStore? store = null,
        Translations? translations = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _settings = settings;
        _translations = translations;
        if (store is not null)
            Files = new PlaylistFileViewModel(session, store, dialogs, Reload);
        Reload();
    }

    /// <summary>
    /// Gets the save and open dialog, when a playlist store was given.
    /// </summary>
    public PlaylistFileViewModel? Files { get; }

    /// <summary>
    /// Gets whether the playlist has no rows.
    /// </summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>
    /// Gets or sets the crossfade switch. The value is the story 16 setting.
    /// </summary>
    public bool IsCrossfadeOn
    {
        get => _settings is not null && string.Equals(
            _settings.GetSetting(SettingKeys.Crossfade, "false"), "true", StringComparison.OrdinalIgnoreCase);
        set
        {
            _settings?.SetSetting(SettingKeys.Crossfade, value ? "true" : "false");
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets whether the next track is chosen at random.
    /// </summary>
    public bool IsShuffleOn
    {
        get => _session.ShuffleEnabled;
        set
        {
            _session.ShuffleEnabled = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets the playlist title.</summary>
    public string TitleText => Text("Label_Playlist", "Playlist");

    /// <summary>Gets the crossfade button text.</summary>
    public string CrossfadeText => Text("Checkbox_Crossfade", "Crossfade");

    /// <summary>Gets the shuffle button text.</summary>
    public string ShuffleText => Text("Checkbox_Shuffle", "Shuffle");

    /// <summary>Gets the clear button text.</summary>
    public string ClearText => Text("Button_Clear_Playlist", "Clear All");

    /// <summary>Gets the empty-state text.</summary>
    public string EmptyText => Text("Label_PlaylistEmpty", "Playlist is Empty");

    /// <summary>Gets the open button tooltip.</summary>
    public string OpenTip => Text("Tooltip_OpenPlaylist", "Open a saved playlist");

    /// <summary>Gets the save button tooltip.</summary>
    public string SaveTip => Text("Tooltip_SavePlaylist", "Save the current playlist");

    /// <summary>Gets the crossfade tooltip.</summary>
    public string CrossfadeTip => Text("Tooltip_Crossfade", "Enable smooth audio transitions between tracks");

    /// <summary>Gets the shuffle tooltip.</summary>
    public string ShuffleTip => Text("Tooltip_Shuffle", "Play the playlist in random order");

    /// <summary>Gets the clear tooltip.</summary>
    public string ClearTip => Text("Tooltip_ClearPlaylist", "Remove all items from the current playlist");

    /// <summary>Gets the remove-row tooltip.</summary>
    public string RemoveTip => Text("Tooltip_RemovePlaylistItem", "Remove this item from the playlist");

    /// <summary>Gets the index column title.</summary>
    public string ColumnIndex => Text("Column_Index", "#");

    /// <summary>Gets the name column title.</summary>
    public string ColumnName => Text("Column_Name", "File name");

    /// <summary>Gets the type column title.</summary>
    public string ColumnType => Text("Column_Type", "Type");

    /// <summary>Gets the duration column title.</summary>
    public string ColumnDuration => Text("Column_Duration", "Duration");

    /// <summary>Gets the actions column title.</summary>
    public string ColumnActions => Text("Column_Actions", "Actions");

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
    /// Plays the previous row. Shuffle picks a different row when it is on.
    /// </summary>
    [RelayCommand]
    private Task PlayPrevious()
    {
        _session.Previous();
        return PlayCurrent();
    }

    /// <summary>
    /// Plays the next row. Shuffle picks a different row when it is on.
    /// </summary>
    [RelayCommand]
    private Task PlayNext()
    {
        if (_session.ShuffleEnabled && _session.Items.Count > 1)
            _session.Shuffle(count => Random.Shared.Next(count));
        else
            _session.Next();

        return PlayCurrent();
    }

    /// <summary>
    /// Saves through the story 23 dialog. An existing name asks for confirmation.
    /// </summary>
    [RelayCommand]
    private Task SavePlaylist() =>
        Files is null ? Task.CompletedTask : Files.SaveCommand.ExecuteAsync(null);

    /// <summary>
    /// Opens through the story 23 dialog.
    /// </summary>
    [RelayCommand]
    private Task OpenPlaylist() =>
        Files is null ? Task.CompletedTask : Files.OpenCommand.ExecuteAsync(null);

    /// <summary>
    /// Removes the row.
    /// </summary>
    /// <param name="item">The row to remove.</param>
    [RelayCommand]
    private void RemoveRow(PlaylistItem? item)
    {
        if (item is null)
            return;

        Remove(item.Index - 1);
    }

    /// <summary>
    /// Rebuilds the rows from the session.
    /// </summary>
    public void Refresh() => Reload();

    private async Task PlayCurrent()
    {
        Reload();
        var path = _session.NowPlaying?.File.FilePath;
        if (!string.IsNullOrWhiteSpace(path))
            await _playback.PlayAsync(path);
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private void Reload()
    {
        Items.Clear();
        foreach (var entry in _session.Items)
            Items.Add(new PlaylistItem(entry));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
