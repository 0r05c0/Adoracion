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

using System.Threading.Tasks;

namespace Adoracion.Core.Updates;

/// <summary>
/// Reads the latest stable release. A failure to reach the host throws, and the check turns that into no update.
/// </summary>
public interface IReleaseSource
{
    /// <summary>
    /// Returns the latest stable release.
    /// </summary>
    /// <returns>The tag and the Windows zip, when one was published.</returns>
    Task<AppRelease> GetLatestAsync();
}
