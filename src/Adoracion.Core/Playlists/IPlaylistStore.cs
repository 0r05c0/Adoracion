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
using Adoracion.Core.Media;

namespace Adoracion.Core.Playlists;

/// <summary>
/// Saves and loads named playlists. Another database is a new adapter.
/// </summary>
public interface IPlaylistStore
{
    /// <summary>
    /// Replaces the items of <paramref name="name"/> and keeps the name when it already exists.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <param name="items">The items in playback order.</param>
    void Save(string name, IReadOnlyList<MediaFile> items);

    /// <summary>
    /// Returns the saved playlist names.
    /// </summary>
    /// <returns>The names in alphabetical order.</returns>
    IReadOnlyList<string> ListNames();

    /// <summary>
    /// Returns the items of <paramref name="name"/> in saved order.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>The items, or an empty list when the name is missing.</returns>
    IReadOnlyList<MediaFile> Load(string name);

    /// <summary>
    /// Deletes the playlist and its items.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    void Delete(string name);

    /// <summary>
    /// Returns whether a playlist named <paramref name="name"/> is stored.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>True when the name is stored.</returns>
    bool Exists(string name);
}
