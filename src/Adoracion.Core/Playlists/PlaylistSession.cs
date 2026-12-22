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
/// Story 37: the selected row and the playing row differ while playback is stopped.
/// Next at the last row stops in list order. With shuffle on, that click builds a new order and plays the next song.
/// Shuffle uses one Fisher-Yates order; Next and Previous walk it.
/// </remarks>
public sealed class PlaylistSession
{
    private readonly List<PlaylistEntry> _items = [];
    private readonly List<int> _shuffleOrder = [];
    private Func<int, int>? _shuffleRandom;
    private int _nowPlayingIndex = -1;
    private int _selectedIndex = -1;
    private int _shuffleCursor = -1;

    /// <summary>
    /// Gets the rows in playback order.
    /// </summary>
    public IReadOnlyList<PlaylistEntry> Items => _items;

    /// <summary>
    /// Gets the zero-based index of the row that is playing, or -1 when playback is stopped.
    /// </summary>
    public int NowPlayingIndex => _nowPlayingIndex;

    /// <summary>
    /// Gets the zero-based index of the selected row, or -1 when nothing is selected.
    /// </summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>
    /// Gets the current item, or null when playback is stopped.
    /// </summary>
    public PlaylistEntry? NowPlaying =>
        _nowPlayingIndex >= 0 && _nowPlayingIndex < _items.Count ? _items[_nowPlayingIndex] : null;

    /// <summary>
    /// Occurs when the playing row starts, changes, or stops.
    /// </summary>
    public event EventHandler? NowPlayingChanged;

    /// <summary>
    /// Gets whether shuffle uses a fixed walk order.
    /// </summary>
    public bool ShuffleEnabled { get; private set; }

    /// <summary>
    /// Gets the shuffle walk order for tests. Empty when shuffle is off.
    /// </summary>
    public IReadOnlyList<int> ShuffleOrder => _shuffleOrder;

    /// <summary>
    /// Gets the position in <see cref="ShuffleOrder"/> for the playing row, or -1.
    /// </summary>
    public int ShuffleCursor => _shuffleCursor;

    /// <summary>
    /// Inserts <paramref name="file"/> at <paramref name="index"/>, or at the end when the index is past the list.
    /// </summary>
    /// <param name="file">The file to add.</param>
    /// <param name="index">The zero-based position. Negative appends.</param>
    public void Insert(MediaFile file, int index = -1)
    {
        ArgumentNullException.ThrowIfNull(file);
        var entry = new PlaylistEntry(file);
        var insertAt = index < 0 || index > _items.Count ? _items.Count : index;
        _items.Insert(insertAt, entry);
        AdjustIndexAfterInsert(insertAt);
        Renumber();
        if (ShuffleEnabled)
            InsertIndexIntoShuffle(insertAt);
    }

    /// <summary>
    /// Appends <paramref name="file"/> when no row already has the same path.
    /// </summary>
    /// <param name="file">The file to add.</param>
    /// <param name="randomSlot">Picks a slot among not-yet-played shuffle rows when shuffle is on.</param>
    /// <returns>False when the file is already in the list.</returns>
    public bool AppendOnce(MediaFile file, Func<int, int>? randomSlot = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        var existing = IndexOfPath(file.FilePath);
        if (existing >= 0)
            return false;

        Insert(file);
        if (ShuffleEnabled && _items.Count > 1)
            PlaceAppendedIndexInRemainingShuffle(_items.Count - 1, randomSlot ?? (_ => 0));

        return true;
    }

    /// <summary>
    /// Selects an existing row or appends <paramref name="file"/>, then marks it as playing.
    /// </summary>
    /// <param name="file">The library row.</param>
    /// <returns>The list index that will play.</returns>
    public int PlayFromLibrary(MediaFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var index = IndexOfPath(file.FilePath);
        if (index < 0)
        {
            Insert(file);
            index = _items.Count - 1;
        }

        if (ShuffleEnabled)
            PlacePlayingIndexInShuffle(index);

        _selectedIndex = index;
        SetNowPlaying(index);
        if (ShuffleEnabled)
            _shuffleCursor = _shuffleOrder.IndexOf(index);

        return index;
    }

    /// <summary>
    /// Finds a row by path, using the current platform path comparison.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>The zero-based index, or -1.</returns>
    public int IndexOfPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return -1;

        for (var i = 0; i < _items.Count; i++)
        {
            var candidate = _items[i].File.FilePath;
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            if (string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Removes the row at <paramref name="index"/> and renumbers the remaining rows.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _items.Count)
            return;

        var wasPlaying = _nowPlayingIndex == index;
        _items[index].File.IsNowPlaying = false;
        _items.RemoveAt(index);
        AdjustIndicesAfterRemove(index);
        if (wasPlaying)
            StopPlayback();

        if (ShuffleEnabled)
            RemoveIndexFromShuffle(index);

        Renumber();
    }

    /// <summary>
    /// Removes every row when nothing is playing, or keeps the playing row when something is playing.
    /// </summary>
    public void Clear()
    {
        if (_nowPlayingIndex >= 0)
            ClearKeepPlaying();
        else
            ClearAll();
    }

    /// <summary>
    /// Removes every row and stops playback.
    /// </summary>
    public void ClearAll()
    {
        foreach (var entry in _items)
            entry.File.IsNowPlaying = false;

        _items.Clear();
        SetPlayingIndex(-1);
        _selectedIndex = -1;
        _shuffleOrder.Clear();
        _shuffleCursor = -1;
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
        AdjustIndicesAfterMove(fromIndex, toIndex);
        if (ShuffleEnabled)
            RemapShuffleAfterMove(fromIndex, toIndex);

        Renumber();
    }

    /// <summary>
    /// Selects a row without starting playback.
    /// </summary>
    /// <param name="index">The zero-based position. An invalid index clears the selection.</param>
    public void SelectRow(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            _selectedIndex = -1;
            return;
        }

        _selectedIndex = index;
    }

    /// <summary>
    /// Stops playback and keeps the selected row.
    /// </summary>
    public void StopPlayback()
    {
        foreach (var entry in _items)
            entry.File.IsNowPlaying = false;

        SetPlayingIndex(-1);
    }

    /// <summary>
    /// Marks <paramref name="index"/> as playing and selected.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    public void BeginPlayback(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            StopPlayback();
            return;
        }

        _selectedIndex = index;
        SetNowPlaying(index);
        if (ShuffleEnabled)
            _shuffleCursor = _shuffleOrder.IndexOf(index);
    }

    /// <summary>
    /// Picks the row transport play should start when nothing is playing.
    /// </summary>
    /// <returns>The list index, or -1 when the playlist is empty.</returns>
    public int ResolveTransportPlayIndex()
    {
        if (_items.Count == 0)
            return -1;

        if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
            return _selectedIndex;

        if (ShuffleEnabled && _shuffleOrder.Count > 0)
            return _shuffleOrder[0];

        return 0;
    }

    /// <summary>
    /// Turns shuffle on with a Fisher-Yates order, or off to return to list order.
    /// </summary>
    /// <param name="enabled">True to shuffle.</param>
    /// <param name="randomInt">Returns a value in [0, upper). Required when enabling.</param>
    public void SetShuffleEnabled(bool enabled, Func<int, int>? randomInt = null)
    {
        if (enabled == ShuffleEnabled)
            return;

        ShuffleEnabled = enabled;
        if (!enabled)
        {
            _shuffleOrder.Clear();
            _shuffleCursor = -1;
            _shuffleRandom = null;
            return;
        }

        ArgumentNullException.ThrowIfNull(randomInt);
        _shuffleRandom = randomInt;
        BuildShuffleOrder(randomInt);
    }

    /// <summary>
    /// Advances at end of track. The last row stops instead of wrapping.
    /// </summary>
    public void EndOfTrack()
    {
        if (_items.Count == 0 || _nowPlayingIndex < 0)
            return;

        AdvanceWhilePlaying(reshuffleAtEnd: false);
    }

    /// <summary>
    /// Moves next or previous. When <paramref name="isPlaying"/> is false, only the selection moves.
    /// </summary>
    /// <param name="isPlaying">True when the transport is playing.</param>
    public void Next(bool isPlaying)
    {
        if (_items.Count == 0)
            return;

        if (!isPlaying)
        {
            MoveSelectionNext();
            return;
        }

        if (_items.Count == 1)
            return;

        AdvanceWhilePlaying(reshuffleAtEnd: true);
    }

    /// <summary>
    /// Moves back. When <paramref name="isPlaying"/> is false, only the selection moves and the first row wraps.
    /// </summary>
    /// <param name="isPlaying">True when the transport is playing.</param>
    public void Previous(bool isPlaying)
    {
        if (_items.Count == 0)
            return;

        if (!isPlaying)
        {
            MoveSelectionPrevious();
            return;
        }

        if (_items.Count == 1)
            return;

        RetreatWhilePlaying();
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

    private void ClearKeepPlaying()
    {
        var keep = _nowPlayingIndex;
        if (keep < 0 || keep >= _items.Count)
        {
            ClearAll();
            return;
        }

        var playing = _items[keep];
        foreach (var entry in _items)
            entry.File.IsNowPlaying = false;

        _items.Clear();
        _items.Add(playing);
        playing.File.IsNowPlaying = true;
        SetPlayingIndex(0);
        _selectedIndex = 0;
        _shuffleOrder.Clear();
        _shuffleCursor = -1;
        Renumber();
    }

    private void MoveSelectionNext()
    {
        if (TryMoveSelectionInShuffle(1))
            return;

        if (_selectedIndex < 0)
            _selectedIndex = 0;
        else if (_selectedIndex < _items.Count - 1)
            _selectedIndex++;
    }

    private void MoveSelectionPrevious()
    {
        if (TryMoveSelectionInShuffle(-1))
            return;

        if (_selectedIndex <= 0)
            _selectedIndex = _items.Count - 1;
        else
            _selectedIndex--;
    }

    private bool TryMoveSelectionInShuffle(int direction)
    {
        if (!ShuffleEnabled || _shuffleOrder.Count == 0)
            return false;

        var cursor = _shuffleOrder.IndexOf(_selectedIndex);
        if (cursor < 0)
            cursor = _shuffleCursor;

        if (direction > 0)
        {
            if (cursor < 0)
                _selectedIndex = _shuffleOrder[0];
            else if (cursor >= _shuffleOrder.Count - 1)
                return true;
            else
                _selectedIndex = _shuffleOrder[cursor + 1];
        }
        else if (cursor <= 0)
            _selectedIndex = _shuffleOrder[^1];
        else
            _selectedIndex = _shuffleOrder[cursor - 1];

        _shuffleCursor = _shuffleOrder.IndexOf(_selectedIndex);
        return true;
    }

    private void AdvanceWhilePlaying(bool reshuffleAtEnd)
    {
        if (ShuffleEnabled && _shuffleOrder.Count > 0)
        {
            if (_shuffleCursor < 0)
                _shuffleCursor = _shuffleOrder.IndexOf(_nowPlayingIndex);

            if (_shuffleCursor >= _shuffleOrder.Count - 1)
            {
                if (!reshuffleAtEnd || !RestartShuffle())
                {
                    StopPlayback();
                    return;
                }
            }

            _shuffleCursor++;
            BeginPlayback(_shuffleOrder[_shuffleCursor]);
            return;
        }

        if (_nowPlayingIndex >= _items.Count - 1)
        {
            StopPlayback();
            return;
        }

        BeginPlayback(_nowPlayingIndex + 1);
    }

    private void RetreatWhilePlaying()
    {
        if (ShuffleEnabled && _shuffleOrder.Count > 0)
        {
            if (_shuffleCursor < 0)
                _shuffleCursor = _shuffleOrder.IndexOf(_nowPlayingIndex);

            if (_shuffleCursor <= 0)
                _shuffleCursor = _shuffleOrder.Count - 1;
            else
                _shuffleCursor--;

            BeginPlayback(_shuffleOrder[_shuffleCursor]);
            return;
        }

        var previous = _nowPlayingIndex <= 0 ? _items.Count - 1 : _nowPlayingIndex - 1;
        BeginPlayback(previous);
    }

    private bool RestartShuffle()
    {
        if (_items.Count <= 1 || _shuffleRandom is null)
            return false;

        BuildShuffleOrder(_shuffleRandom);
        return _shuffleOrder.Count > 1;
    }

    private void BuildShuffleOrder(Func<int, int> randomInt)
    {
        var upcoming = new List<int>();
        for (var i = 0; i < _items.Count; i++)
        {
            if (i != _nowPlayingIndex)
                upcoming.Add(i);
        }

        FisherYates(upcoming, randomInt);
        _shuffleOrder.Clear();
        if (_nowPlayingIndex >= 0)
            _shuffleOrder.Add(_nowPlayingIndex);

        _shuffleOrder.AddRange(upcoming);
        _shuffleCursor = _nowPlayingIndex >= 0 ? 0 : -1;
    }

    private static void FisherYates(List<int> order, Func<int, int> randomInt)
    {
        for (var i = order.Count - 1; i > 0; i--)
        {
            var j = randomInt(i + 1);
            if (j < 0)
                j = 0;
            if (j > i)
                j = i;

            (order[i], order[j]) = (order[j], order[i]);
        }
    }

    private void PlacePlayingIndexInShuffle(int listIndex)
    {
        var existing = _shuffleOrder.IndexOf(listIndex);
        if (existing >= 0)
        {
            _shuffleOrder.RemoveAt(existing);
            if (_shuffleCursor > existing)
                _shuffleCursor--;
        }

        var at = _shuffleCursor < 0 ? 0 : Math.Clamp(_shuffleCursor, 0, _shuffleOrder.Count);
        _shuffleOrder.Insert(at, listIndex);
        _shuffleCursor = at;
    }

    private void PlaceAppendedIndexInRemainingShuffle(int listIndex, Func<int, int> randomSlot)
    {
        var existing = _shuffleOrder.IndexOf(listIndex);
        if (existing >= 0)
            _shuffleOrder.RemoveAt(existing);

        if (_shuffleOrder.Count == 0)
        {
            _shuffleOrder.Add(listIndex);
            return;
        }

        var start = _shuffleCursor < 0 ? 0 : _shuffleCursor + 1;
        if (start > _shuffleOrder.Count)
            start = _shuffleOrder.Count;

        var remaining = _shuffleOrder.Count - start;
        var slot = remaining <= 0 ? _shuffleOrder.Count : start + randomSlot(remaining);
        if (slot < start)
            slot = start;
        if (slot > _shuffleOrder.Count)
            slot = _shuffleOrder.Count;

        _shuffleOrder.Insert(slot, listIndex);
    }

    private void InsertIndexIntoShuffle(int listIndex)
    {
        for (var i = 0; i < _shuffleOrder.Count; i++)
        {
            if (_shuffleOrder[i] >= listIndex)
                _shuffleOrder[i]++;
        }

        if (!_shuffleOrder.Contains(listIndex))
            _shuffleOrder.Add(listIndex);
    }

    private void RemoveIndexFromShuffle(int removedIndex)
    {
        for (var i = _shuffleOrder.Count - 1; i >= 0; i--)
        {
            if (_shuffleOrder[i] == removedIndex)
                _shuffleOrder.RemoveAt(i);
            else if (_shuffleOrder[i] > removedIndex)
                _shuffleOrder[i]--;
        }

        if (_shuffleCursor >= _shuffleOrder.Count)
            _shuffleCursor = _shuffleOrder.Count - 1;
    }

    private void RemapShuffleAfterMove(int fromIndex, int toIndex)
    {
        for (var i = 0; i < _shuffleOrder.Count; i++)
            _shuffleOrder[i] = RemapIndexAfterMove(_shuffleOrder[i], fromIndex, toIndex);

        if (_nowPlayingIndex >= 0)
            _shuffleCursor = _shuffleOrder.IndexOf(_nowPlayingIndex);
    }

    private static int RemapIndexAfterMove(int index, int fromIndex, int toIndex)
    {
        if (index == fromIndex)
            return toIndex;

        if (fromIndex < toIndex)
        {
            if (index > fromIndex && index <= toIndex)
                return index - 1;
        }
        else if (index >= toIndex && index < fromIndex)
            return index + 1;

        return index;
    }

    private void AdjustIndexAfterInsert(int insertAt)
    {
        if (_nowPlayingIndex >= insertAt)
            SetPlayingIndex(_nowPlayingIndex + 1);
        if (_selectedIndex >= insertAt)
            _selectedIndex++;
    }

    private void AdjustIndicesAfterRemove(int removedIndex)
    {
        if (_nowPlayingIndex == removedIndex)
            SetPlayingIndex(-1);
        else if (_nowPlayingIndex > removedIndex)
            SetPlayingIndex(_nowPlayingIndex - 1);

        if (_selectedIndex == removedIndex)
            _selectedIndex = -1;
        else if (_selectedIndex > removedIndex)
            _selectedIndex--;
    }

    private void AdjustIndicesAfterMove(int fromIndex, int toIndex)
    {
        SetPlayingIndex(RemapIndexAfterMove(_nowPlayingIndex, fromIndex, toIndex));
        if (_selectedIndex >= 0)
            _selectedIndex = RemapIndexAfterMove(_selectedIndex, fromIndex, toIndex);
    }

    private void SetNowPlaying(int index)
    {
        for (var i = 0; i < _items.Count; i++)
            _items[i].File.IsNowPlaying = i == index;

        SetPlayingIndex(index);
    }

    private void SetPlayingIndex(int index)
    {
        if (_nowPlayingIndex == index)
            return;

        _nowPlayingIndex = index;
        NowPlayingChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Renumber()
    {
        for (var i = 0; i < _items.Count; i++)
            _items[i].Index = i + 1;
    }
}
