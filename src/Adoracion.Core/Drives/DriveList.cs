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

namespace Adoracion.Core.Drives;

/// <summary>
/// The USB tab. It hides the system volume, clears a selection that disappeared, and stays empty without throwing.
/// </summary>
public sealed class DriveList
{
    private readonly IDriveSource _source;

    /// <summary>
    /// Creates an empty list until <see cref="Refresh"/> runs.
    /// </summary>
    /// <param name="source">The drive adapter. Tests pass a fake snapshot.</param>
    public DriveList(IDriveSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Drives = [];
    }

    /// <summary>
    /// Gets the volumes after the last refresh. The system volume is not included.
    /// </summary>
    public IReadOnlyList<DriveVolume> Drives { get; private set; }

    /// <summary>
    /// Gets or sets the selected volume id. A refresh clears it when that volume is gone.
    /// </summary>
    public string? SelectedId { get; set; }

    /// <summary>
    /// Gets a value indicating whether the tab has nothing to show.
    /// </summary>
    public bool IsEmpty => Drives.Count == 0;

    /// <summary>
    /// Reads the adapter and drops the system volume. A missing selection becomes no selection.
    /// </summary>
    public void Refresh()
    {
        Drives = _source.Snapshot().Where(volume => !volume.IsSystem).ToArray();
        if (SelectedId is not null && Drives.All(volume => volume.Id != SelectedId))
            SelectedId = null;
    }
}
