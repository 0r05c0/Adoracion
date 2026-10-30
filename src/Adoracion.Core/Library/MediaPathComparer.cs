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
using System.IO;

namespace Adoracion.Core.Library;

/// <summary>
/// Compares media paths. Windows paths ignore case. Linux paths do not.
/// </summary>
public sealed class MediaPathComparer : IEqualityComparer<string>
{
    private readonly StringComparer _comparer;

    /// <summary>
    /// Creates a comparer that ignores case when <paramref name="ignoreCase"/> is true.
    /// </summary>
    /// <param name="ignoreCase">True on Windows, where paths are not case-sensitive.</param>
    public MediaPathComparer(bool ignoreCase)
    {
        _comparer = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    }

    /// <summary>
    /// Creates the comparer for the operating system the process is running on.
    /// </summary>
    /// <returns>A case-insensitive comparer on Windows, and a case-sensitive comparer elsewhere.</returns>
    public static MediaPathComparer ForCurrentSystem() => new(OperatingSystem.IsWindows());

    /// <summary>
    /// Returns whether two paths name the same file for this operating system.
    /// </summary>
    /// <param name="x">The first path.</param>
    /// <param name="y">The second path.</param>
    /// <returns>True when the normalized paths match.</returns>
    public bool Equals(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
            return true;
        if (x is null || y is null)
            return false;

        return _comparer.Equals(Normalize(x), Normalize(y));
    }

    /// <summary>
    /// Returns a hash code that matches <see cref="Equals"/>.
    /// </summary>
    /// <param name="obj">The path.</param>
    /// <returns>The hash code of the normalized path.</returns>
    public int GetHashCode(string obj) => _comparer.GetHashCode(Normalize(obj));

    private static string Normalize(string path) =>
        path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
}
