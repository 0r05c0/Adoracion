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
using Adoracion.Core.Favorites;
using Adoracion.Core.Library;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Stores favorites in memory for tests.
/// </summary>
public sealed class FakeFavoriteStore : IFavoriteStore
{
    private readonly MediaPathComparer _comparer;
    private readonly List<string> _paths = [];

    /// <summary>
    /// Creates a store that compares paths with <paramref name="comparer"/>.
    /// </summary>
    /// <param name="comparer">The path comparer. When omitted, paths are compared as on Windows.</param>
    public FakeFavoriteStore(MediaPathComparer? comparer = null)
    {
        _comparer = comparer ?? new MediaPathComparer(ignoreCase: true);
    }

    /// <summary>
    /// Adds <paramref name="path"/> when it is not already stored.
    /// </summary>
    /// <param name="path">The media path. An empty path is ignored.</param>
    public void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Contains(path))
            return;

        _paths.Add(path);
    }

    /// <summary>
    /// Removes paths that compare equal to <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The media path. An empty path is ignored.</param>
    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        _paths.RemoveAll(existing => _comparer.Equals(existing, path));
    }

    /// <summary>
    /// Returns whether <paramref name="path"/> is stored.
    /// </summary>
    /// <param name="path">The media path.</param>
    /// <returns>True when a stored path compares equal.</returns>
    public bool Contains(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        foreach (var existing in _paths)
        {
            if (_comparer.Equals(existing, path))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the stored paths.
    /// </summary>
    /// <returns>The favorite paths.</returns>
    public IReadOnlyList<string> GetAll() => _paths.ToArray();
}
