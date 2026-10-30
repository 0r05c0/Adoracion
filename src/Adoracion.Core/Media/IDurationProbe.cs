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

using System.Threading;
using System.Threading.Tasks;

namespace Adoracion.Core.Media;

/// <summary>
/// Reads the length of an audio or video file. Images are not probed.
/// </summary>
public interface IDurationProbe
{
    /// <summary>
    /// Returns the duration of <paramref name="path"/> in milliseconds, or null when it cannot be read.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The duration, or null.</returns>
    Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default);
}
