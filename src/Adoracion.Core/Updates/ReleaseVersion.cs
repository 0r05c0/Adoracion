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

namespace Adoracion.Core.Updates;

/// <summary>
/// Compares a GitHub release tag with the running assembly version.
/// </summary>
public static class ReleaseVersion
{
    /// <summary>
    /// Returns whether <paramref name="tag"/> is a higher version than <paramref name="local"/>.
    /// A leading <c>v</c> is ignored. A tag that is not a version is not an update.
    /// </summary>
    /// <param name="tag">The release tag.</param>
    /// <param name="local">The version of the running build.</param>
    /// <returns>True when the tag is a higher version.</returns>
    public static bool IsNewer(string? tag, Version local)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var text = tag.Trim();
        if (text[0] is 'v' or 'V')
            text = text[1..];

        return Version.TryParse(text, out var remote) && remote > local;
    }
}
