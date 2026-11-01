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

namespace Adoracion.Core.Drives;

/// <summary>
/// Lists volumes for the USB tab. Windows and Linux each have an adapter. There is no macOS adapter.
/// </summary>
public interface IDriveSource
{
    /// <summary>
    /// Returns the volumes the adapter currently sees. The caller may poll this.
    /// </summary>
    /// <returns>The volumes. An empty list means no external drive is present.</returns>
    IReadOnlyList<DriveVolume> Snapshot();
}
