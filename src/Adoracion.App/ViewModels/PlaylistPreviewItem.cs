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

namespace Adoracion.App.ViewModels;

/// <summary>
/// One row in the save or open preview. Removing it does not edit the live playlist until open is accepted.
/// </summary>
public sealed class PlaylistPreviewItem
{
    /// <summary>
    /// Creates a preview row for <paramref name="file"/>.
    /// </summary>
    /// <param name="file">The media file shown in the dialog.</param>
    public PlaylistPreviewItem(MediaFile file) => File = file;

    /// <summary>
    /// Gets the file this row will save or open.
    /// </summary>
    public MediaFile File { get; }

    /// <summary>
    /// Gets the name shown in the preview.
    /// </summary>
    public string Title => string.IsNullOrWhiteSpace(File.Name) ? File.FilePath ?? string.Empty : File.Name;
}
