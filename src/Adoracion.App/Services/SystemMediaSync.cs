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
using System.ComponentModel;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Keeps the system media session aligned with the operator transport. A shell command runs that transport command.
/// </summary>
public sealed class SystemMediaSync
{
    private readonly PlayerViewModel _player;
    private readonly PlaylistViewModel _playlist;
    private readonly ISystemMediaService _media;
    private readonly IUiScheduler _scheduler;
    private readonly SystemMediaPace _pace = new();
    private readonly Func<long> _clock;
    private bool _closed;

    /// <summary>
    /// Watches <paramref name="player"/> and <paramref name="playlist"/> and publishes their session.
    /// </summary>
    /// <param name="player">The operator transport. This is the window's view model, not a second resolve.</param>
    /// <param name="playlist">The operator playlist.</param>
    /// <param name="media">The system media port.</param>
    /// <param name="scheduler">Posts a shell command onto the operator thread. Tests pass the inline scheduler.</param>
    /// <param name="clock">Milliseconds for the position pace. Tests pass this. The app uses the tick clock.</param>
    public SystemMediaSync(
        PlayerViewModel player,
        PlaylistViewModel playlist,
        ISystemMediaService media,
        IUiScheduler scheduler,
        Func<long>? clock = null)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _media = media ?? throw new ArgumentNullException(nameof(media));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _clock = clock ?? (() => Environment.TickCount64);
        _player.PropertyChanged += OnPlayerChanged;
        // Reload clears the rows and then fills them. IsEmpty is raised after the fill, so a publish does not see the empty gap.
        _playlist.PropertyChanged += OnPlaylistChanged;
        _media.CommandRequested += OnCommand;
        Publish();
    }

    /// <summary>
    /// Clears the session. The composition root calls this when the operator window closes.
    /// </summary>
    public void Close()
    {
        if (_closed)
            return;

        _closed = true;
        _player.PropertyChanged -= OnPlayerChanged;
        _playlist.PropertyChanged -= OnPlaylistChanged;
        _media.CommandRequested -= OnCommand;
        _media.Clear();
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
        if (e.PropertyName == nameof(PlaylistViewModel.IsEmpty))
            Publish();
    }

    private void OnCommand(object? sender, SystemMediaCommand command) =>
        _scheduler.Post(() =>
        {
            if (!_closed)
                Run(command);
        });

    private void Run(SystemMediaCommand command)
    {
        switch (command.Kind)
        {
            case SystemMediaCommandKind.Play:
                if (!_player.IsPlaying)
                    _player.TogglePlayPauseCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Pause:
                if (_player.IsPlaying)
                    _player.TogglePlayPauseCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Toggle:
                _player.TogglePlayPauseCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Stop:
                _player.StopCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Next:
                _playlist.PlayNextCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Previous:
                _playlist.PlayPreviousCommand.Execute(null);
                break;
            case SystemMediaCommandKind.Seek:
                if (!IgnoreSeek())
                    _player.CurrentTimeMs = command.PositionMs;
                break;
        }
    }

    private bool IgnoreSeek()
    {
        if (_player.DurationMs <= 0)
            return true;

        var current = CurrentRow();
        if (current is null || IsImage(current))
            return true;

        return !IsAudioOrVideo(current);
    }

    private void Publish()
    {
        if (_closed)
            return;

        var snapshot = Build();
        if (_pace.Accepts(snapshot, _clock()))
            _media.Publish(snapshot);
    }

    private SystemMediaSnapshot Build()
    {
        var volume = _player.Volume;
        if (_playlist.Items.Count == 0)
            return Idle(volume, canPlay: false, canGoNext: false, canGoPrevious: false);

        var current = CurrentRow();
        if (current is null)
            return Idle(volume, canPlay: true, canGoNext: true, canGoPrevious: true);

        if (IsImage(current))
        {
            return new SystemMediaSnapshot(
                SystemPlaybackState.Stopped,
                current.Title,
                _player.CurrentTimeMs,
                _player.DurationMs,
                canPlay: true,
                canPause: false,
                canStop: true,
                canGoNext: true,
                canGoPrevious: true,
                canSeek: false,
                artPath: current.Path,
                trackIndex: current.Index,
                volume: volume);
        }

        var playing = _player.IsPlaying && IsAudioOrVideo(current);
        var state = playing ? SystemPlaybackState.Playing : SystemPlaybackState.Paused;
        return new SystemMediaSnapshot(
            state,
            current.Title,
            _player.CurrentTimeMs,
            _player.DurationMs,
            canPlay: true,
            canPause: true,
            canStop: true,
            canGoNext: true,
            canGoPrevious: true,
            canSeek: _player.DurationMs > 0,
            trackIndex: current.Index,
            volume: volume);
    }

    private static SystemMediaSnapshot Idle(int volume, bool canPlay, bool canGoNext, bool canGoPrevious) =>
        new(
            SystemPlaybackState.Stopped,
            string.Empty,
            0,
            0,
            canPlay,
            canPause: false,
            canStop: false,
            canGoNext,
            canGoPrevious,
            canSeek: false,
            volume: volume);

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
