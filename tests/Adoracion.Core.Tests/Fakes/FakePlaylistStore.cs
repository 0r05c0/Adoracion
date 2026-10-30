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
using System.Linq;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Stores playlists in memory for tests.
/// </summary>
public sealed class FakePlaylistStore : IPlaylistStore
{
    private readonly Dictionary<string, List<MediaFile>> _playlists = new(StringComparer.Ordinal);

    /// <summary>
    /// Replaces the items of <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <param name="items">The items in playback order.</param>
    public void Save(string name, IReadOnlyList<MediaFile> items)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The playlist name is required.", nameof(name));

        ArgumentNullException.ThrowIfNull(items);
        _playlists[name] = items.Select(Copy).ToList();
    }

    /// <summary>
    /// Returns the saved names in alphabetical order.
    /// </summary>
    /// <returns>The playlist names.</returns>
    public IReadOnlyList<string> ListNames() => _playlists.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Returns the saved items, or an empty list when the name is missing.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>The items in saved order.</returns>
    public IReadOnlyList<MediaFile> Load(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !_playlists.TryGetValue(name, out var items))
            return [];

        return items.Select(Copy).ToArray();
    }

    /// <summary>
    /// Deletes the playlist and its items.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    public void Delete(string name) => _playlists.Remove(name);

    /// <summary>
    /// Returns whether <paramref name="name"/> is stored.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>True when the name is stored.</returns>
    public bool Exists(string name) => !string.IsNullOrWhiteSpace(name) && _playlists.ContainsKey(name);

    private static MediaFile Copy(MediaFile item) => new()
    {
        Name = item.Name,
        FilePath = item.FilePath,
        Duration = item.Duration,
        Type = item.Type,
        IsFavorite = item.IsFavorite,
        IsMissing = item.IsMissing,
        IsNowPlaying = item.IsNowPlaying
    };
}
