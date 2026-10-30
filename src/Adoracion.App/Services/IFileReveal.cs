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

namespace Adoracion.App.Services;

/// <summary>
/// Opens a path in the file manager. Explorer on Windows, xdg-open on Linux.
/// </summary>
public interface IFileReveal
{
    /// <summary>
    /// Shows <paramref name="path"/> in the file manager.
    /// </summary>
    /// <param name="path">A file or a folder.</param>
    void Reveal(string path);
}
