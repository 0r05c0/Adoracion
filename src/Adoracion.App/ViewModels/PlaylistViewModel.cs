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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Favorites;
using Adoracion.Core.Input;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Playback;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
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
    private readonly DurationReader? _durations;
    private readonly IUiScheduler? _scheduler;
    private readonly IFavoriteStore? _favorites;
    private readonly Crossfade? _crossfade;
    private readonly IPlaylistFilePrompt? _prompt;
    private readonly IPlaylistStore? _store;
    private readonly Func<string?, bool> _fileExists;
    private readonly AudienceViewModel? _audience;
    private int _reloadDepth;
    private int _durationPass;

    /// <summary>
    /// Creates the panel.
    /// </summary>
    /// <param name="session">The in-memory playlist.</param>
    /// <param name="playback">Plays the row the operator opens.</param>
    /// <param name="dialogs">Confirms a clear when the session has rows.</param>
    /// <param name="settings">Stores the crossfade switch. Tests omit it.</param>
    /// <param name="store">Saved playlists for the open and save buttons. Tests omit it.</param>
    /// <param name="translations">Button and column text. Tests omit it.</param>
    /// <param name="durations">Reads audio and video lengths. Tests omit it.</param>
    /// <param name="scheduler">Posts a filled duration back to the operator thread. Tests omit it.</param>
    /// <param name="favorites">Marks a path as a favorite. Tests omit it.</param>
    /// <param name="crossfade">Fades a track change when the switch is on. Tests omit it.</param>
    /// <param name="prompt">Shows the save and open dialog. Tests omit it.</param>
    /// <param name="fileExists">Checks a path when a playlist is opened. Tests omit it.</param>
    /// <param name="audience">Shows a still image. Tests omit it when the audience window is not under test.</param>
    public PlaylistViewModel(
        PlaylistSession session,
        IPlaybackService playback,
        IDialogService dialogs,
        ISettingsStore? settings = null,
        IPlaylistStore? store = null,
        Translations? translations = null,
        DurationReader? durations = null,
        IUiScheduler? scheduler = null,
        IFavoriteStore? favorites = null,
        Crossfade? crossfade = null,
        IPlaylistFilePrompt? prompt = null,
        Func<string?, bool>? fileExists = null,
        AudienceViewModel? audience = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _settings = settings;
        _translations = translations;
        _durations = durations;
        _scheduler = scheduler;
        _favorites = favorites;
        _crossfade = crossfade;
        _prompt = prompt;
        _store = store;
        _fileExists = fileExists ?? (path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));
        _audience = audience;
        if (store is not null)
            Files = new PlaylistFileViewModel(store, dialogs, translations);
        _playback.PlaybackStateChanged += (_, _) => PostPlayingRow();
        Reload();
        // The catalog keeps this listen for the life of the panel.
        _ = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>
    /// Gets the save and open dialog, when a playlist store was given.
    /// </summary>
    public PlaylistFileViewModel? Files { get; }

    /// <summary>
    /// Completes when the latest duration pass finishes. Tests await it.
    /// </summary>
    public Task DurationsReady { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Runs after a star click so the Favoritos tab can list the path.
    /// </summary>
    public Action? FavoritesChanged { get; set; }

    /// <summary>
    /// Gets whether the playlist has no rows.
    /// </summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>
    /// Gets the track count for the mini player, in the saved language.
    /// </summary>
    public string CountText => string.Format(CultureInfo.InvariantCulture, Text("Label_MiniPlayerCount", "{0} tracks"), Items.Count);

    /// <summary>
    /// Gets the large title. A current row wins. While nothing is current, the selected row is used.
    /// </summary>
    public string NowPlayingTitle
    {
        get
        {
            foreach (var item in Items)
            {
                if (item.IsCurrent)
                    return item.Title;
            }

            return SelectedItem?.Title ?? string.Empty;
        }
    }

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
            _session.SetShuffleEnabled(value, value ? count => Random.Shared.Next(count) : null);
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
    /// Gets or sets the selected row for the list box.
    /// </summary>
    public PlaylistItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_reloadDepth > 0)
                return;

            if (!SetProperty(ref _selectedItem, value))
                return;

            foreach (var row in Items)
                row.SetSelected(ReferenceEquals(row, value));

            if (value is null)
                _session.SelectRow(-1);
            else
                _session.SelectRow(value.Index - 1);

            OnPropertyChanged(nameof(NowPlayingTitle));
        }
    }

    private PlaylistItem? _selectedItem;

    /// <summary>
    /// Appends <paramref name="file"/> once at the end of the list.
    /// </summary>
    /// <param name="file">The media file.</param>
    public void Add(MediaFile file)
    {
        if (!_session.AppendOnce(file, count => Random.Shared.Next(count)))
            return;

        Reload();
    }

    /// <summary>
    /// Appends or jumps to a library row and starts it immediately.
    /// </summary>
    /// <param name="file">The library row.</param>
    public async Task PlayFromLibraryAsync(MediaFile file)
    {
        var fadeOut = _playback.IsPlaying;
        _session.PlayFromLibrary(file);
        Reload();
        await PlayCurrentAsync(fadeOut);
    }

    /// <summary>
    /// Selects a row without starting playback.
    /// </summary>
    /// <param name="item">The row to select.</param>
    [RelayCommand]
    private void SelectRow(PlaylistItem? item)
    {
        if (item is null)
            return;

        SelectedItem = item;
    }

    /// <summary>
    /// Starts the row the operator double-clicked. A missing file keeps the row that is already playing.
    /// </summary>
    /// <param name="item">The row under the pointer.</param>
    public async Task PlayRowAsync(PlaylistItem? item)
    {
        if (item is null)
            return;

        var index = item.Index - 1;
        if (index < 0 || index >= _session.Items.Count)
            return;

        var file = _session.Items[index].File;
        var path = file.FilePath;
        if (string.IsNullOrWhiteSpace(path) || !FileIsPresent(path))
        {
            await ReportMissingRowAsync(file, index);
            return;
        }

        if (file.IsMissing)
            _session.MarkMissing(index, false);

        // An in-progress item fades only when crossfade is on. Otherwise the new row replaces it at once.
        var fadeOut = _playback.IsPlaying;
        _session.BeginPlayback(index);
        Reload();
        await PlayCurrentAsync(fadeOut);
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
        var wasPlaying = _session.NowPlayingIndex == index;
        _session.RemoveAt(index);
        if (wasPlaying)
            StopPlayback();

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

        ClearPlaylist();
    }

    /// <summary>
    /// Clears the playlist without a dialog. Playing keeps the current row; stopped clears every row.
    /// </summary>
    public void ClearPlaylist()
    {
        if (_session.Items.Count == 0)
            return;

        _session.Clear();
        Reload();
    }

    /// <summary>
    /// Returns the saved playlist names in store order.
    /// </summary>
    public IReadOnlyList<string> ListSavedPlaylists() =>
        _store?.ListNames() ?? Array.Empty<string>();

    /// <summary>
    /// Replaces the session with a saved playlist and starts the first row.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    public async Task PlaySavedPlaylistAsync(string name)
    {
        if (_store is null || string.IsNullOrWhiteSpace(name) || !_store.Exists(name))
            return;

        ReplaceWith(_store.Load(name));
        if (Items.Count == 0)
            return;

        await PlayRowAsync(Items[0]);
    }

    /// <summary>
    /// Appends every row from a saved playlist.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    public void EnqueueSavedPlaylist(string name)
    {
        if (_store is null || string.IsNullOrWhiteSpace(name) || !_store.Exists(name))
            return;

        var added = false;
        foreach (var file in _store.Load(name))
        {
            if (_session.AppendOnce(file, count => Random.Shared.Next(count)))
                added = true;
        }

        if (added)
            Reload();
    }

    /// <summary>
    /// Moves to the previous row. Playback follows when audio, video, or a still is up.
    /// </summary>
    [RelayCommand]
    private Task PlayPrevious()
    {
        var active = RowIsActive;
        _session.Previous(active);
        Reload();
        if (!active)
            return Task.CompletedTask;

        return _session.NowPlayingIndex < 0 ? StopTransport() : PlayCurrentAsync(fadeOut: true);
    }

    /// <summary>
    /// Moves to the next row. Playback follows when audio, video, or a still is up.
    /// </summary>
    [RelayCommand]
    private Task PlayNext()
    {
        var active = RowIsActive;
        _session.Next(active);
        Reload();
        if (!active)
            return Task.CompletedTask;

        return _session.NowPlayingIndex < 0 ? StopTransport() : PlayCurrentAsync(fadeOut: true);
    }

    private Task StopTransport()
    {
        StopPlayback();
        return Task.CompletedTask;
    }

    private void StopPlayback()
    {
        _crossfade?.Cancel();
        _playback.Stop();
        _audience?.ClearPresentation();
    }

    /// <summary>
    /// Advances at end of track and plays the next row when one exists.
    /// A still has no engine timeline, so end of track leaves that row where it is.
    /// </summary>
    public async Task HandleEndOfTrackAsync()
    {
        if (IsHoldingImage)
            return;

        _session.EndOfTrack();
        Reload();
        if (_session.NowPlayingIndex < 0)
        {
            StopPlayback();
            return;
        }

        await PlayCurrentAsync(fadeOut: false);
    }

    /// <summary>
    /// Starts the row the transport chose while stopped.
    /// </summary>
    public async Task StartTransportPlayAsync()
    {
        var index = _session.ResolveTransportPlayIndex();
        if (index < 0)
            return;

        _session.BeginPlayback(index);
        Reload();
        await PlayCurrentAsync(fadeOut: false);
    }

    /// <summary>
    /// Opens the save dialog. An empty playlist does nothing. A name that is already stored cannot be saved.
    /// </summary>
    [RelayCommand]
    private async Task SavePlaylist()
    {
        if (Files is null || _prompt is null || _session.Items.Count == 0)
            return;

        Files.BeginSave(_session.Items.Select(entry => entry.File).ToArray());
        await _prompt.ShowAsync(Files);
    }

    /// <summary>
    /// Opens the open dialog. Accepting replaces the playlist and stops the current row.
    /// </summary>
    [RelayCommand]
    private async Task OpenPlaylist()
    {
        if (Files is null || _prompt is null)
            return;

        Files.BeginOpen();
        if (!await _prompt.ShowAsync(Files) || Files.AcceptedItems is null)
            return;

        ReplaceWith(Files.AcceptedItems);
    }

    /// <summary>
    /// Runs Ctrl+S and Ctrl+O. Those keys open the save and open dialogs.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    /// <returns>True when the key was save or open.</returns>
    public async Task<bool> ApplyHotkeyAsync(OperatorKey key, OperatorModifiers modifiers)
    {
        var match = HotkeyMap.Find(key, modifiers);
        if (match?.Action == OperatorAction.SavePlaylist)
        {
            await SavePlaylist();
            return true;
        }

        if (match?.Action == OperatorAction.OpenPlaylist)
        {
            await OpenPlaylist();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Marks or clears the favorite for this row's path. Other rows of that path follow.
    /// </summary>
    /// <param name="item">The row whose star was clicked.</param>
    [RelayCommand]
    private void ToggleFavorite(PlaylistItem? item)
    {
        if (_favorites is null || string.IsNullOrWhiteSpace(item?.Path))
            return;

        if (_favorites.Contains(item.Path))
            _favorites.Remove(item.Path);
        else
            _favorites.Add(item.Path);

        RefreshFavoriteMarks();
        FavoritesChanged?.Invoke();
    }

    /// <summary>
    /// Reads the favorite store onto the current rows. The list is not rebuilt.
    /// </summary>
    public void RefreshFavoriteMarks()
    {
        foreach (var item in Items)
            item.SetFavorite(IsFavoritePath(item.Path));
    }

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

    private async Task PlayCurrentAsync(bool fadeOut)
    {
        var file = _session.NowPlaying?.File;
        var path = file?.FilePath;
        if (file is null || string.IsNullOrWhiteSpace(path))
            return;

        // The audience draws an image. Media Foundation, GStreamer, and LibVLC never open it.
        if (file.Type == MediaType.Image || MediaClassifier.IsImageFile(path))
        {
            await ShowImageAsync(file, path);
            return;
        }

        if (_crossfade is null)
        {
            HoldOutgoingVideo(path);
            await _playback.PlayAsync(path);
            return;
        }

        await _crossfade.TransitionAsync(
            path,
            _playback.Volume,
            fadeOut && _playback.IsPlaying,
            () => HoldOutgoingVideo(path));
    }

    private void HoldOutgoingVideo(string path)
    {
        // The engine replaces frames as soon as the next file opens, so the copy has to happen first.
        if (MediaClassifier.IsVideoFile(path))
            _audience?.CaptureOutgoingVideo();
    }

    private async Task ShowImageAsync(MediaFile file, string path)
    {
        if (!FileIsPresent(path))
        {
            await ReportMissingImageAsync(file);
            return;
        }

        if (file.IsMissing && _session.NowPlayingIndex >= 0)
        {
            file.IsMissing = false;
            _session.MarkMissing(_session.NowPlayingIndex, false);
            Reload();
        }

        // Crossfade is an audio ramp. Stopping the engine lets the still replace audio or video.
        if (_crossfade is { IsBusy: true })
            _crossfade.Cancel();
        if (_playback.IsPlaying)
            _playback.Stop();

        _audience?.Show(path);
    }

    private async Task ReportMissingImageAsync(MediaFile file)
    {
        file.IsMissing = true;
        if (_session.NowPlayingIndex >= 0)
            _session.MarkMissing(_session.NowPlayingIndex);

        _session.StopPlayback();
        StopPlayback();
        _audience?.Show(file.FilePath);
        Reload();
        await ShowMissingFileAsync(file.FilePath ?? string.Empty);
    }

    private async Task ReportMissingRowAsync(MediaFile file, int index)
    {
        // The click already moved the selection. Playback stays on the row that was playing.
        _session.MarkMissing(index);
        Reload();
        await ShowMissingFileAsync(file.FilePath ?? string.Empty);
    }

    private Task ShowMissingFileAsync(string path) =>
        _dialogs.ShowErrorAsync(
            Text("Error_FileNotFound", "The file is missing.") + Environment.NewLine + path,
            Text("Error_Title", "Missing file"));

    private bool FileIsPresent(string path)
    {
        // A missing or unreadable image is a dialog. It must not escape as an exception.
        try
        {
            return _fileExists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private bool IsHoldingImage
    {
        get
        {
            var file = _session.NowPlaying?.File;
            if (file is null || file.IsMissing)
                return false;

            return file.Type == MediaType.Image || MediaClassifier.IsImageFile(file.FilePath);
        }
    }

    private bool RowIsActive => _playback.IsPlaying || IsHoldingImage || _session.NowPlayingIndex >= 0;

    private void ReplaceWith(IReadOnlyList<MediaFile> items)
    {
        // The v1 window drops the playing item. Stop a running file or a held still so the transport matches that cleared row.
        if (RowIsActive)
            StopPlayback();

        _session.ClearAll();
        foreach (var item in items)
        {
            item.IsNowPlaying = false;
            item.IsMissing = !_fileExists(item.FilePath);
            _session.Insert(item);
        }

        Reload();
    }

    private void RefreshLabels()
    {
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(CrossfadeText));
        OnPropertyChanged(nameof(ShuffleText));
        OnPropertyChanged(nameof(ClearText));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(OpenTip));
        OnPropertyChanged(nameof(SaveTip));
        OnPropertyChanged(nameof(CrossfadeTip));
        OnPropertyChanged(nameof(ShuffleTip));
        OnPropertyChanged(nameof(ClearTip));
        OnPropertyChanged(nameof(RemoveTip));
        OnPropertyChanged(nameof(ColumnIndex));
        OnPropertyChanged(nameof(ColumnName));
        OnPropertyChanged(nameof(ColumnType));
        OnPropertyChanged(nameof(ColumnDuration));
        OnPropertyChanged(nameof(ColumnActions));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(NowPlayingTitle));
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private void PostPlayingRow()
    {
        if (_scheduler is null)
            ApplyPlayingRow();
        else
            _scheduler.Post(ApplyPlayingRow);
    }

    private void ApplyPlayingRow()
    {
        foreach (var item in Items)
            item.SetPlaying(item.IsCurrent);

        OnPropertyChanged(nameof(NowPlayingTitle));
    }

    private bool IsFavoritePath(string? path) =>
        _favorites is not null && !string.IsNullOrWhiteSpace(path) && _favorites.Contains(path);

    private void Reload()
    {
        _reloadDepth++;
        try
        {
            var selectedIndex = _session.SelectedIndex;
            Items.Clear();
            foreach (var entry in _session.Items)
            {
                var item = new PlaylistItem(entry, entry.Index - 1 == selectedIndex);
                item.SetFavorite(IsFavoritePath(entry.File.FilePath));
                Items.Add(item);
            }

            _selectedItem = selectedIndex >= 0 && selectedIndex < Items.Count ? Items[selectedIndex] : null;
            OnPropertyChanged(nameof(SelectedItem));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(CountText));
            ApplyPlayingRow();
            DurationsReady = FillDurationsAsync(++_durationPass);
        }
        finally
        {
            _reloadDepth--;
        }
    }

    private async Task FillDurationsAsync(int pass)
    {
        if (_durations is null)
            return;

        foreach (var item in Items.ToArray())
        {
            if (pass != _durationPass)
                return;

            if (item.IsImage || !string.IsNullOrWhiteSpace(item.DurationText))
                continue;

            var file = item.Entry.File;
            await _durations.ReadAsync(file);
            if (pass != _durationPass || string.IsNullOrWhiteSpace(file.Duration))
                continue;

            void Publish()
            {
                if (pass == _durationPass && Items.Contains(item))
                    item.PublishDuration();
            }

            if (_scheduler is null)
                Publish();
            else
                _scheduler.Post(Publish);
        }
    }
}
