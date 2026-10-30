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

namespace Adoracion.Core.Favorites;

/// <summary>
/// Remembers favorite media paths. Another database is a new adapter.
/// </summary>
public interface IFavoriteStore
{
    /// <summary>
    /// Adds <paramref name="path"/> when it is not already a favorite. An empty path is ignored.
    /// </summary>
    /// <param name="path">The media path.</param>
    void Add(string path);

    /// <summary>
    /// Removes <paramref name="path"/>. An empty path is ignored.
    /// </summary>
    /// <param name="path">The media path.</param>
    void Remove(string path);

    /// <summary>
    /// Returns whether <paramref name="path"/> is a favorite.
    /// </summary>
    /// <param name="path">The media path.</param>
    /// <returns>True when the path matches a stored favorite.</returns>
    bool Contains(string path);

    /// <summary>
    /// Returns the stored favorite paths.
    /// </summary>
    /// <returns>The favorite paths. Duplicate paths are not included.</returns>
    IReadOnlyList<string> GetAll();
}
