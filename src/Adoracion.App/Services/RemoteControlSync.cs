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
    private readonly IRemoteControlHost _host;
    private readonly IUiScheduler _scheduler;
    private readonly RemotePace _pace = new();
    private readonly Func<long> _clock;
    private readonly List<PlaylistItem> _watched = new();
    private bool _closed;

    /// <summary>
    /// Watches <paramref name="player"/> and <paramref name="playlist"/> and publishes their session.
    /// </summary>
    /// <param name="player">The operator transport. This is the window's view model, not a second resolve.</param>
    /// <param name="playlist">The operator playlist.</param>
    /// <param name="host">The phone host.</param>
    /// <param name="scheduler">Posts a phone command onto the operator thread. Tests pass the inline scheduler.</param>
    /// <param name="clock">Milliseconds for the position pace. Tests pass this. The app uses the tick clock.</param>
    public RemoteControlSync(
        PlayerViewModel player,
        PlaylistViewModel playlist,
        IRemoteControlHost host,
        IUiScheduler scheduler,
        Func<long>? clock = null)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _clock = clock ?? (() => Environment.TickCount64);
        _player.PropertyChanged += OnPlayerChanged;
        _playlist.PropertyChanged += OnPlaylistChanged;
        _playlist.Items.CollectionChanged += OnItemsChanged;
        _host.CommandReceived += OnCommand;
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
        Unwatch();
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.IsPlaying)
            or nameof(PlayerViewModel.CurrentTimeMs)
            or nameof(PlayerViewModel.DurationMs)
            or nameof(PlayerViewModel.Volume))
            Publish();
    }

    private void OnPlaylistChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlaylistViewModel.IsEmpty) or nameof(PlaylistViewModel.IsShuffleOn))
            Publish();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchItems();
        Publish();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistItem.DurationText))
            Publish();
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
        }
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

    private void Publish()
    {
        if (_closed)
            return;

        var snapshot = Build();
        if (_pace.Accepts(snapshot, _clock()))
            _host.Publish(snapshot);
    }

    private RemoteSnapshot Build()
    {
        var rows = Rows();
        var volume = _player.Volume;
        var shuffle = _playlist.IsShuffleOn;
        if (_playlist.Items.Count == 0)
            return new RemoteSnapshot(RemotePlaybackState.Stopped, string.Empty, 0, 0, volume, shuffle, rows);

        var current = CurrentRow();
        if (current is null)
            return new RemoteSnapshot(RemotePlaybackState.Stopped, string.Empty, _player.CurrentTimeMs, _player.DurationMs, volume, shuffle, rows);

        if (IsImage(current))
        {
            return new RemoteSnapshot(
                RemotePlaybackState.Stopped,
                current.Title,
                _player.CurrentTimeMs,
                _player.DurationMs,
                volume,
                shuffle,
                rows);
        }

        var playing = _player.IsPlaying && IsAudioOrVideo(current);
        var state = playing ? RemotePlaybackState.Playing : RemotePlaybackState.Paused;
        return new RemoteSnapshot(state, current.Title, _player.CurrentTimeMs, _player.DurationMs, volume, shuffle, rows);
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
