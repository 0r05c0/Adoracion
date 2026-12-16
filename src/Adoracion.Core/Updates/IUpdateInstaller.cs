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
using System.Threading.Tasks;

namespace Adoracion.Core.Updates;

/// <summary>
/// Replaces the running Windows build. The version compare does not call this.
/// </summary>
public interface IUpdateInstaller
{
    /// <summary>
    /// Downloads <paramref name="packageUrl"/> and applies it. Progress is a percentage from 0 to 100.
    /// </summary>
    /// <param name="packageUrl">The Windows zip from the release.</param>
    /// <param name="progress">Receives the download percentage. Null skips progress.</param>
    Task InstallAsync(Uri packageUrl, IProgress<int>? progress);
}
