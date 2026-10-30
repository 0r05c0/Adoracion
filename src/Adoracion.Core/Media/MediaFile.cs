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

namespace Adoracion.Core.Media;

/// <summary>
/// One media file in the library or the current playlist.
/// </summary>
public sealed class MediaFile
{
    /// <summary>
    /// Gets or sets the full path of the file.
    /// </summary>
    public string? FilePath { get; set; }

    /// <summary>
    /// Gets or sets the display name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the duration already formatted for display.
    /// </summary>
    public string? Duration { get; set; }

    /// <summary>
    /// Gets or sets whether the operator marked the file as a favorite.
    /// </summary>
    public bool IsFavorite { get; set; }

    /// <summary>
    /// Gets or sets whether the file could not be found on disk.
    /// </summary>
    public bool IsMissing { get; set; }

    /// <summary>
    /// Gets or sets whether this file is the one currently playing.
    /// </summary>
    public bool IsNowPlaying { get; set; }

    /// <summary>
    /// Gets or sets the classification of <see cref="FilePath"/>.
    /// </summary>
    public MediaType Type { get; set; }
}
