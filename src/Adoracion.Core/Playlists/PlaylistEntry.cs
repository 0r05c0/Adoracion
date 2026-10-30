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

using Adoracion.Core.Media;

namespace Adoracion.Core.Playlists;

/// <summary>
/// One row in the current playlist.
/// </summary>
public sealed class PlaylistEntry
{
    /// <summary>
    /// Creates a row for <paramref name="file"/>.
    /// </summary>
    /// <param name="file">The media file.</param>
    public PlaylistEntry(MediaFile file)
    {
        File = file ?? throw new System.ArgumentNullException(nameof(file));
    }

    /// <summary>
    /// Gets the media file.
    /// </summary>
    public MediaFile File { get; }

    /// <summary>
    /// Gets the 1-based position. The session renumbers this after insert, remove, and reorder.
    /// </summary>
    public int Index { get; internal set; }
}
