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
using System.Collections.Specialized;
using System.ComponentModel;
using System.Threading;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Remote;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.Services;

/// <summary>
/// Keeps the phone page aligned with the operator transport. A phone command runs that transport command.
/// </summary>
public sealed class RemoteControlSync
{
    private readonly PlayerViewModel _player;
    private readonly PlaylistViewModel _playlist;
    private readonly LibraryViewModel? _library;
    private readonly IRemoteControlHost _host;
    private readonly IUiScheduler _scheduler;
    private readonly RemotePace _pace = new();
    private readonly Func<long> _clock;
    private readonly Action<Action> _worker;
    private readonly List<PlaylistItem> _watched = new();
    private readonly List<LibraryTab> _watchedTabs = new();
    private bool _closed;
    private bool _rowsDirty = true;
    private bool _libraryDirty = true;
    private int _publishQueued;

    /// <summary>
    /// Watches <paramref name="player"/> and <paramref name="playlist"/> and publishes their session.
    /// </summary>
    /// <param name="player">The operator transport. This is the window's view model, not a second resolve.</param>
    /// <param name="playlist">The operator playlist.</param>
    /// <param name="host">The phone host.</param>
    /// <param name="scheduler">Posts a phone command onto the operator thread. Tests pass the inline scheduler.</param>
    /// <param name="clock">Milliseconds for the position pace. Tests pass this. The app uses the tick clock.</param>
    /// <param name="library">The operator library. Phone search uses its tabs.</param>
    /// <param name="worker">Runs snapshot publish off the operator thread. Tests omit it and publish inline.</param>
    public RemoteControlSync(
        PlayerViewModel player,
        PlaylistViewModel playlist,
        IRemoteControlHost host,
        IUiScheduler scheduler,
        Func<long>? clock = null,
        LibraryViewModel? library = null,
        Action<Action>? worker = null)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _library = library;
        _clock = clock ?? (() => Environment.TickCount64);
        _worker = worker ?? (work => work());
        _player.PropertyChanged += OnPlayerChanged;
        _playlist.PropertyChanged += OnPlaylistChanged;
        _playlist.Items.CollectionChanged += OnItemsChanged;
        _host.CommandReceived += OnCommand;
        if (_library is not null)
        {
            _library.Tabs.CollectionChanged += OnLibraryTabsChanged;
            _library.LibraryChanged += OnLibraryContentsChanged;
            WatchTabs();
        }

        WatchItems();
        Publish();
    }

    /// <summary>
    /// Stops publishing. The composition root calls this when the operator window closes.
    /// </summary>
    public void Close()
    {
        if (_closed)
            return;

        _closed = true;
        _player.PropertyChanged -= OnPlayerChanged;
        _playlist.PropertyChanged -= OnPlaylistChanged;
        _playlist.Items.CollectionChanged -= OnItemsChanged;
        _host.CommandReceived -= OnCommand;
        if (_library is not null)
        {
            _library.Tabs.CollectionChanged -= OnLibraryTabsChanged;
            _library.LibraryChanged -= OnLibraryContentsChanged;
        }

        UnwatchTabs();
        Unwatch();
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.CurrentTimeMs))
        {
            Publish(playheadOnly: true);
            return;
        }

        if (e.PropertyName is nameof(PlayerViewModel.IsPlaying)
            or nameof(PlayerViewModel.DurationMs)
            or nameof(PlayerViewModel.Volume))
            Publish();
    }

    private void OnPlaylistChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlaylistViewModel.IsEmpty) or nameof(PlaylistViewModel.IsShuffleOn))
        {
            _rowsDirty = true;
            Publish();
        }
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchItems();
        _rowsDirty = true;
        Publish();
    }

    private void OnLibraryTabsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchTabs();
        _libraryDirty = true;
        Publish();
    }

    private void OnLibraryContentsChanged()
    {
        _libraryDirty = true;
        Publish();
    }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryTab.DisplayTitle))
        {
            _libraryDirty = true;
            Publish();
        }
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlaylistItem.DurationText) or nameof(PlaylistItem.IsCurrent) or nameof(PlaylistItem.IsMissing))
        {
            _rowsDirty = true;
            Publish();
        }
    }

    private void WatchItems()
    {
        Unwatch();
        foreach (var item in _playlist.Items)
        {
            item.PropertyChanged += OnItemChanged;
            _watched.Add(item);
        }
    }

    private void Unwatch()
    {
        foreach (var item in _watched)
            item.PropertyChanged -= OnItemChanged;

        _watched.Clear();
    }

    private void WatchTabs()
    {
        UnwatchTabs();
        if (_library is null)
            return;

        foreach (var tab in _library.Tabs)
        {
            tab.PropertyChanged += OnTabChanged;
            _watchedTabs.Add(tab);
        }
    }

    private void UnwatchTabs()
    {
        foreach (var tab in _watchedTabs)
            tab.PropertyChanged -= OnTabChanged;

        _watchedTabs.Clear();
    }

    private void OnCommand(object? sender, RemoteCommand command) =>
        _scheduler.Post(() =>
        {
            if (!_closed)
                Run(command);
        });

    private void Run(RemoteCommand command)
    {
        switch (command.Kind)
        {
            case RemoteCommandKind.Play:
                if (!_player.IsPlaying)
                    _player.TogglePlayPauseCommand.Execute(null);
                break;
            case RemoteCommandKind.Pause:
                if (_player.IsPlaying)
                    _player.TogglePlayPauseCommand.Execute(null);
                break;
            case RemoteCommandKind.Toggle:
                _player.TogglePlayPauseCommand.Execute(null);
                break;
            case RemoteCommandKind.Stop:
                _player.StopCommand.Execute(null);
                break;
            case RemoteCommandKind.Next:
                _playlist.PlayNextCommand.Execute(null);
                break;
            case RemoteCommandKind.Previous:
                _playlist.PlayPreviousCommand.Execute(null);
                break;
            case RemoteCommandKind.Seek:
                if (!IgnoreSeek())
                    _player.CurrentTimeMs = command.PositionMs;
                break;
            case RemoteCommandKind.SetVolume:
                _player.Volume = command.Volume;
                break;
            case RemoteCommandKind.PlayIndex:
                if (command.Index >= 0 && command.Index < _playlist.Items.Count)
                    _ = _playlist.PlayRowAsync(_playlist.Items[command.Index]);
                break;
            case RemoteCommandKind.Shuffle:
                _playlist.IsShuffleOn = command.Enabled;
                break;
            case RemoteCommandKind.Move:
                if (command.Index >= 0
                    && command.Index < _playlist.Items.Count
                    && command.ToIndex >= 0
                    && command.ToIndex < _playlist.Items.Count)
                    _playlist.Drop(command.Index, command.ToIndex);
                break;
            case RemoteCommandKind.PlayLibrary:
                _ = PlayLibraryAsync(command.TabId, command.Index);
                break;
            case RemoteCommandKind.EnqueueLibrary:
                EnqueueLibrary(command.TabId, command.Index);
                break;
            case RemoteCommandKind.Remove:
                if (command.Index >= 0 && command.Index < _playlist.Items.Count)
                    _playlist.Remove(command.Index);
                break;
            case RemoteCommandKind.Clear:
                _playlist.ClearPlaylist();
                break;
            case RemoteCommandKind.PlayPlaylist:
                _ = PlaySavedPlaylistAsync(command.Name);
                break;
            case RemoteCommandKind.EnqueuePlaylist:
                _playlist.EnqueueSavedPlaylist(command.Name);
                break;
        }
    }

    private async System.Threading.Tasks.Task PlaySavedPlaylistAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        await _playlist.PlaySavedPlaylistAsync(name);
    }

    private async System.Threading.Tasks.Task PlayLibraryAsync(string tabId, int index)
    {
        if (_library is null || string.IsNullOrWhiteSpace(tabId) || index < 0)
            return;

        var file = FindLibraryFile(tabId, index);
        if (file is null)
            return;

        if (_library.PlayCommand.CanExecute(file))
            await _library.PlayCommand.ExecuteAsync(file);
    }

    private void EnqueueLibrary(string tabId, int index)
    {
        if (_library is null || string.IsNullOrWhiteSpace(tabId) || index < 0)
            return;

        var file = FindLibraryFile(tabId, index);
        if (file is null)
            return;

        if (_library.AddToPlaylistCommand.CanExecute(file))
            _library.AddToPlaylistCommand.Execute(file);
    }

    private MediaFile? FindLibraryFile(string tabId, int index)
    {
        if (_library is null)
            return null;

        var folderIndex = 0;
        foreach (var tab in _library.Tabs)
        {
            var id = TabId(tab, ref folderIndex);
            if (!string.Equals(id, tabId, StringComparison.Ordinal))
                continue;

            if (index < 0 || index >= tab.Files.Count)
                return null;

            return tab.Files[index];
        }

        return null;
    }

    private bool IgnoreSeek()
    {
        var current = CurrentRow();
        if (current is null || IsImage(current))
            return true;

        if (!IsAudioOrVideo(current))
            return true;

        return _player.DurationMs <= 0;
    }

    private void Publish(bool playheadOnly = false)
    {
        if (_closed)
            return;

        // A playhead tick only needs transport state. Rows and library tabs go out when they change.
        if (playheadOnly && !_rowsDirty && !_libraryDirty)
        {
            var playhead = BuildPlayhead();
            if (_pace.Accepts(playhead, _clock()))
                Send(playhead);
            return;
        }

        var snapshot = Build();
        if (_pace.Accepts(snapshot, _clock()))
            Send(snapshot);
    }

    private void Send(RemoteSnapshot snapshot)
    {
        if (Interlocked.Exchange(ref _publishQueued, 1) == 1)
        {
            _queued = snapshot;
            return;
        }

        _worker(() =>
        {
            try
            {
                if (!_closed)
                    _host.Publish(snapshot);

                var next = Interlocked.Exchange(ref _queued, null);
                while (next is not null && !_closed)
                {
                    _host.Publish(next);
                    next = Interlocked.Exchange(ref _queued, null);
                }
            }
            finally
            {
                Volatile.Write(ref _publishQueued, 0);
                var leftover = Volatile.Read(ref _queued);
                if (leftover is not null && Interlocked.CompareExchange(ref _publishQueued, 1, 0) == 0)
                    Send(leftover);
            }
        });
    }

    private RemoteSnapshot? _queued;

    private RemoteSnapshot BuildPlayhead()
    {
        var picture = Transport();
        return RemoteSnapshot.Playhead(
            picture.State,
            picture.Title,
            picture.PositionMs,
            picture.DurationMs,
            picture.Volume,
            picture.Shuffle);
    }

    private RemoteSnapshot Build()
    {
        var includeLibrary = _libraryDirty;
        var rows = Rows();
        var tabs = includeLibrary ? LibraryTabs() : [];
        var playlists = _playlist.ListSavedPlaylists();
        _rowsDirty = false;
        _libraryDirty = false;
        var picture = Transport();
        return new RemoteSnapshot(
            picture.State,
            picture.Title,
            picture.PositionMs,
            picture.DurationMs,
            picture.Volume,
            picture.Shuffle,
            rows,
            tabs,
            playlists,
            includeRows: true,
            includeLibrary);
    }

    private (RemotePlaybackState State, string Title, long PositionMs, long DurationMs, int Volume, bool Shuffle) Transport()
    {
        var volume = _player.Volume;
        var shuffle = _playlist.IsShuffleOn;
        if (_playlist.Items.Count == 0)
            return (RemotePlaybackState.Stopped, string.Empty, 0, 0, volume, shuffle);

        var current = CurrentRow();
        if (current is null)
            return (RemotePlaybackState.Stopped, string.Empty, _player.CurrentTimeMs, _player.DurationMs, volume, shuffle);

        if (IsImage(current))
            return (RemotePlaybackState.Stopped, current.Title, _player.CurrentTimeMs, _player.DurationMs, volume, shuffle);

        var playing = _player.IsPlaying && IsAudioOrVideo(current);
        var state = playing ? RemotePlaybackState.Playing : RemotePlaybackState.Paused;
        return (state, current.Title, _player.CurrentTimeMs, _player.DurationMs, volume, shuffle);
    }

    private List<RemoteRow> Rows()
    {
        var rows = new List<RemoteRow>(_playlist.Items.Count);
        foreach (var item in _playlist.Items)
        {
            rows.Add(new RemoteRow(
                item.Index - 1,
                item.Title,
                item.DurationText,
                item.IsCurrent && !item.IsMissing));
        }

        return rows;
    }

    private List<RemoteLibraryTab> LibraryTabs()
    {
        if (_library is null)
            return [];

        var tabs = new List<RemoteLibraryTab>(_library.Tabs.Count);
        var folderIndex = 0;
        foreach (var tab in _library.Tabs)
        {
            _library.EnsureLoaded(tab);
            var files = new List<RemoteLibraryFile>(tab.Files.Count);
            for (var i = 0; i < tab.Files.Count; i++)
            {
                var file = tab.Files[i];
                files.Add(new RemoteLibraryFile(i, file.Name ?? string.Empty, file.Duration ?? string.Empty));
            }

            tabs.Add(new RemoteLibraryTab(TabId(tab, ref folderIndex), TabTitle(tab), files));
        }

        return tabs;
    }

    private static string TabId(LibraryTab tab, ref int folderIndex)
    {
        if (tab.IsHymns)
            return "hymns";
        if (string.Equals(tab.Title, LibraryViewModel.FavoritesTitle, StringComparison.Ordinal))
            return "favorites";
        if (tab.IsUsb)
            return "usb";

        var id = "folder:" + folderIndex;
        folderIndex++;
        return id;
    }

    private static string TabTitle(LibraryTab tab)
    {
        if (!string.IsNullOrWhiteSpace(tab.DisplayTitle))
            return tab.DisplayTitle;

        if (tab.IsUsb)
            return LibraryViewModel.UsbTitle;

        return tab.Title;
    }

    private PlaylistItem? CurrentRow()
    {
        foreach (var item in _playlist.Items)
        {
            if (item.IsCurrent && !item.IsMissing)
                return item;
        }

        return null;
    }

    private static bool IsImage(PlaylistItem item) =>
        item.IsImage || MediaClassifier.IsImageFile(item.Path);

    private static bool IsAudioOrVideo(PlaylistItem item) =>
        item.IsAudio || item.IsVideo || MediaClassifier.IsAudioFile(item.Path) || MediaClassifier.IsVideoFile(item.Path);
}
