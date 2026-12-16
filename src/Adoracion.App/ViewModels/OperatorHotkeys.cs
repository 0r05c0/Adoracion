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
using System.Threading.Tasks;
using Adoracion.Core.Input;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Runs an operator shortcut on the transport, the playlist, or the library search.
/// The operator window and the audience window both call this type.
/// </summary>
public sealed class OperatorHotkeys
{
    /// <summary>
    /// Gets how many volume points one arrow press adds or removes.
    /// </summary>
    public const int VolumeStep = 5;

    private readonly PlayerViewModel _player;
    private readonly PlaylistViewModel _playlist;
    private readonly Func<bool> _searchHasFocus;
    private readonly Action _focusSearch;
    private readonly Action _clearSearchFocus;
    private readonly Action _showOperator;

    /// <summary>
    /// Creates the runner.
    /// </summary>
    /// <param name="player">Play, pause, stop, volume, and seek.</param>
    /// <param name="playlist">Save and open.</param>
    /// <param name="searchHasFocus">True when the library search box has the keyboard.</param>
    /// <param name="focusSearch">Moves the keyboard to the library search box.</param>
    /// <param name="clearSearchFocus">Moves the keyboard off the library search box.</param>
    /// <param name="showOperator">Brings the operator window forward for search, save, and open.</param>
    public OperatorHotkeys(
        PlayerViewModel player,
        PlaylistViewModel playlist,
        Func<bool> searchHasFocus,
        Action focusSearch,
        Action clearSearchFocus,
        Action showOperator)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _searchHasFocus = searchHasFocus ?? throw new ArgumentNullException(nameof(searchHasFocus));
        _focusSearch = focusSearch ?? throw new ArgumentNullException(nameof(focusSearch));
        _clearSearchFocus = clearSearchFocus ?? throw new ArgumentNullException(nameof(clearSearchFocus));
        _showOperator = showOperator ?? throw new ArgumentNullException(nameof(showOperator));
    }

    /// <summary>
    /// Returns whether <paramref name="key"/> and <paramref name="modifiers"/> are a shortcut.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    /// <returns>True when the map has this combination.</returns>
    public bool Matches(OperatorKey key, OperatorModifiers modifiers) =>
        HotkeyMap.Find(key, modifiers) is not null;

    /// <summary>
    /// Runs the shortcut. An unknown combination does nothing.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    /// <returns>True when the combination is a shortcut.</returns>
    public async Task<bool> ApplyAsync(OperatorKey key, OperatorModifiers modifiers)
    {
        var match = HotkeyMap.Find(key, modifiers);
        if (match is null)
            return false;

        switch (match.Value.Action)
        {
            case OperatorAction.PlayPause:
                await _player.TogglePlayPauseCommand.ExecuteAsync(null);
                return true;
            case OperatorAction.StopOrClearSearch:
                if (_searchHasFocus())
                    _clearSearchFocus();
                else
                    await _player.StopCommand.ExecuteAsync(null);
                return true;
            case OperatorAction.FocusLibrarySearch:
                _showOperator();
                _focusSearch();
                return true;
            case OperatorAction.SavePlaylist:
            case OperatorAction.OpenPlaylist:
                _showOperator();
                return await _playlist.ApplyHotkeyAsync(key, modifiers);
            case OperatorAction.VolumeUp:
                _player.Volume = Math.Min(PlayerViewModel.MaximumVolume, _player.Volume + VolumeStep);
                return true;
            case OperatorAction.VolumeDown:
                _player.Volume = Math.Max(PlayerViewModel.MinimumVolume, _player.Volume - VolumeStep);
                return true;
            case OperatorAction.SeekBack:
                Seek(-match.Value.SeekMilliseconds);
                return true;
            case OperatorAction.SeekForward:
                Seek(match.Value.SeekMilliseconds);
                return true;
            default:
                return false;
        }
    }

    private void Seek(int deltaMilliseconds)
    {
        var next = _player.CurrentTimeMs + deltaMilliseconds;
        if (next < 0)
            next = 0;

        var limit = _player.DurationMs;
        if (limit > 0 && next > limit)
            next = limit;

        _player.CurrentTimeMs = next;
    }
}
