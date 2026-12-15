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

using System.Collections.Generic;
using System.ComponentModel;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One row in the playlist panel.
/// </summary>
public sealed class PlaylistItem : INotifyPropertyChanged
{
    /// <summary>
    /// Creates a row for <paramref name="entry"/>.
    /// </summary>
    /// <param name="entry">The session row.</param>
    /// <param name="isSelected">True when this row is the operator selection.</param>
    public PlaylistItem(PlaylistEntry entry, bool isSelected = false)
    {
        Entry = entry;
        IsSelected = isSelected;
    }

    /// <summary>
    /// Gets the session row.
    /// </summary>
    public PlaylistEntry Entry { get; }

    /// <summary>
    /// Gets the title shown in the list.
    /// </summary>
    public string Title => Entry.File.Name ?? string.Empty;

    /// <summary>
    /// Gets the file path.
    /// </summary>
    public string? Path => Entry.File.FilePath;

    /// <summary>
    /// Gets the 1-based position.
    /// </summary>
    public int Index => Entry.Index;

    /// <summary>
    /// Gets a value indicating whether this row is the operator selection.
    /// </summary>
    public bool IsSelected { get; private set; }

    /// <summary>
    /// Marks this row as the operator selection.
    /// </summary>
    /// <param name="selected">True when this row is selected.</param>
    public void SetSelected(bool selected) => IsSelected = selected;

    /// <summary>
    /// Gets a value indicating whether this row is the one playing.
    /// </summary>
    public bool IsCurrent => Entry.File.IsNowPlaying;

    /// <summary>
    /// Gets whether the index column shows the three bars instead of <see cref="Index"/>.
    /// </summary>
    public bool ShowsBars { get; private set; }

    private IReadOnlyList<double> _rowBars = VisualizerBars.Scale(null, VisualizerBars.RowCount);

    /// <summary>
    /// Gets the three bar scales for this row. They stay short until this row is the one playing.
    /// </summary>
    public IReadOnlyList<double> RowBars => _rowBars;

    /// <summary>
    /// Shows <paramref name="bars"/> in place of the index, or puts the index back.
    /// </summary>
    /// <param name="show">True when this row is the one playing.</param>
    /// <param name="bars">The three scales. Ignored when <paramref name="show"/> is false.</param>
    public void SetBars(bool show, IReadOnlyList<double> bars)
    {
        var next = show ? bars : VisualizerBars.Scale(null, VisualizerBars.RowCount);
        if (ShowsBars == show && SameBars(next))
            return;

        ShowsBars = show;
        _rowBars = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowsBars)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RowBars)));
    }

    private bool SameBars(IReadOnlyList<double> bars)
    {
        if (bars.Count != _rowBars.Count)
            return false;

        for (var index = 0; index < bars.Count; index++)
        {
            if (bars[index] != _rowBars[index])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Occurs when the duration text or the favorite mark changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets whether this file is a favorite.
    /// </summary>
    public bool IsFavorite { get; private set; }

    /// <summary>
    /// Shows or clears the star for this row.
    /// </summary>
    /// <param name="favorite">True when the path is in the favorite store.</param>
    public void SetFavorite(bool favorite)
    {
        if (IsFavorite == favorite)
            return;

        IsFavorite = favorite;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFavorite)));
    }

    /// <summary>
    /// Gets the formatted length from the duration probe.
    /// </summary>
    public string DurationText => Entry.File.Duration ?? string.Empty;

    /// <summary>
    /// Tells the row that <see cref="MediaFile.Duration"/> was filled.
    /// </summary>
    public void PublishDuration() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DurationText)));

    /// <summary>
    /// Gets a value indicating whether the file is missing.
    /// </summary>
    public bool IsMissing => Entry.File.IsMissing;

    /// <summary>Gets whether the row is audio.</summary>
    public bool IsAudio => Entry.File.Type == MediaType.Audio;

    /// <summary>Gets whether the row is video.</summary>
    public bool IsVideo => Entry.File.Type == MediaType.Video;

    /// <summary>Gets whether the row is an image.</summary>
    public bool IsImage => Entry.File.Type == MediaType.Image;
}
