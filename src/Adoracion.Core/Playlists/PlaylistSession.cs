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
using Adoracion.Core.Media;

namespace Adoracion.Core.Playlists;

/// <summary>
/// The playlist the operator is playing. It does not write SQL.
/// </summary>
/// <remarks>
/// Next wraps from the last item to the first.
/// End of track at the last item stops and does not wrap.
/// Previous wraps from the first item to the last.
/// Shuffle picks an index other than the current one when another item exists.
/// </remarks>
public sealed class PlaylistSession
{
    private readonly List<PlaylistEntry> _items = [];
    private int _nowPlayingIndex = -1;

    /// <summary>
    /// Gets the rows in playback order.
    /// </summary>
    public IReadOnlyList<PlaylistEntry> Items => _items;

    /// <summary>
    /// Gets the zero-based index of the current item, or -1 when playback is stopped.
    /// </summary>
    public int NowPlayingIndex => _nowPlayingIndex;

    /// <summary>
    /// Gets the current item, or null when playback is stopped.
    /// </summary>
    public PlaylistEntry? NowPlaying =>
        _nowPlayingIndex >= 0 && _nowPlayingIndex < _items.Count ? _items[_nowPlayingIndex] : null;

    /// <summary>
    /// Gets or sets whether the next track is chosen at random.
    /// </summary>
    public bool ShuffleEnabled { get; set; }

    /// <summary>
    /// Inserts <paramref name="file"/> at <paramref name="index"/>, or at the end when the index is past the list.
    /// </summary>
    /// <param name="file">The file to add.</param>
    /// <param name="index">The zero-based position. Negative appends.</param>
    public void Insert(MediaFile file, int index = -1)
    {
        ArgumentNullException.ThrowIfNull(file);
        var entry = new PlaylistEntry(file);
        if (index < 0 || index > _items.Count)
            _items.Add(entry);
        else
        {
            _items.Insert(index, entry);
            if (_nowPlayingIndex >= index)
                _nowPlayingIndex++;
        }

        Renumber();
    }

    /// <summary>
    /// Removes the row at <paramref name="index"/> and renumbers the remaining rows.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _items.Count)
            return;

        _items[index].File.IsNowPlaying = false;
        _items.RemoveAt(index);
        if (_nowPlayingIndex == index)
            _nowPlayingIndex = -1;
        else if (_nowPlayingIndex > index)
            _nowPlayingIndex--;

        Renumber();
    }

    /// <summary>
    /// Removes every row and stops playback.
    /// </summary>
    public void Clear()
    {
        foreach (var entry in _items)
            entry.File.IsNowPlaying = false;

        _items.Clear();
        _nowPlayingIndex = -1;
    }

    /// <summary>
    /// Moves the row at <paramref name="fromIndex"/> to <paramref name="toIndex"/> and renumbers.
    /// </summary>
    /// <param name="fromIndex">The current zero-based position.</param>
    /// <param name="toIndex">The new zero-based position.</param>
    public void Move(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= _items.Count)
            return;

        if (toIndex < 0)
            toIndex = 0;
        if (toIndex >= _items.Count)
            toIndex = _items.Count - 1;
        if (fromIndex == toIndex)
            return;

        var entry = _items[fromIndex];
        _items.RemoveAt(fromIndex);
        _items.Insert(toIndex, entry);
        if (_nowPlayingIndex == fromIndex)
            _nowPlayingIndex = toIndex;
        else if (fromIndex < _nowPlayingIndex && toIndex >= _nowPlayingIndex)
            _nowPlayingIndex--;
        else if (fromIndex > _nowPlayingIndex && toIndex <= _nowPlayingIndex)
            _nowPlayingIndex++;

        Renumber();
    }

    /// <summary>
    /// Makes <paramref name="index"/> the current item.
    /// </summary>
    /// <param name="index">The zero-based position. An invalid index stops playback.</param>
    public void Select(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            Stop();
            return;
        }

        SetNowPlaying(index);
    }

    /// <summary>
    /// Advances, wrapping from the last item to the first.
    /// </summary>
    public void Next()
    {
        if (_items.Count == 0)
            return;

        var next = _nowPlayingIndex < 0 ? 0 : (_nowPlayingIndex + 1) % _items.Count;
        SetNowPlaying(next);
    }

    /// <summary>
    /// Advances, and stops when the current item is the last one.
    /// </summary>
    public void EndOfTrack()
    {
        if (_items.Count == 0 || _nowPlayingIndex < 0)
            return;

        if (_nowPlayingIndex >= _items.Count - 1)
        {
            Stop();
            return;
        }

        SetNowPlaying(_nowPlayingIndex + 1);
    }

    /// <summary>
    /// Moves back, wrapping from the first item to the last.
    /// </summary>
    public void Previous()
    {
        if (_items.Count == 0)
            return;

        var previous = _nowPlayingIndex <= 0 ? _items.Count - 1 : _nowPlayingIndex - 1;
        SetNowPlaying(previous);
    }

    /// <summary>
    /// Jumps to an index from <paramref name="nextIndex"/> other than the current one when another item exists.
    /// </summary>
    /// <param name="nextIndex">Returns a candidate index for the given item count.</param>
    public void Shuffle(Func<int, int> nextIndex)
    {
        ArgumentNullException.ThrowIfNull(nextIndex);
        if (_items.Count == 0)
            return;
        if (_items.Count == 1)
        {
            SetNowPlaying(0);
            return;
        }

        var choice = nextIndex(_items.Count);
        if (choice == _nowPlayingIndex || choice < 0 || choice >= _items.Count)
        {
            var start = _nowPlayingIndex < 0 ? 0 : _nowPlayingIndex;
            choice = (start + 1) % _items.Count;
        }

        SetNowPlaying(choice);
    }

    /// <summary>
    /// Sets the missing-file flag on the row at <paramref name="index"/>.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    /// <param name="missing">True when the file is not on disk.</param>
    public void MarkMissing(int index, bool missing = true)
    {
        if (index < 0 || index >= _items.Count)
            return;

        _items[index].File.IsMissing = missing;
    }

    private void Stop()
    {
        foreach (var entry in _items)
            entry.File.IsNowPlaying = false;

        _nowPlayingIndex = -1;
    }

    private void SetNowPlaying(int index)
    {
        for (var i = 0; i < _items.Count; i++)
            _items[i].File.IsNowPlaying = i == index;

        _nowPlayingIndex = index;
    }

    private void Renumber()
    {
        for (var i = 0; i < _items.Count; i++)
            _items[i].Index = i + 1;
    }
}
