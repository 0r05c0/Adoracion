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
/// The GitHub repository whose stable releases this app compares.
/// </summary>
public static class ReleaseCatalog
{
    /// <summary>Gets the repository owner.</summary>
    public const string Owner = "0r05c0";

    /// <summary>Gets the repository name.</summary>
    public const string Repository = "Experimental-adoracion";

    /// <summary>Gets the latest stable release. GitHub leaves drafts and prereleases out of this address.</summary>
    public static Uri LatestApi { get; } = new($"https://api.github.com/repos/{Owner}/{Repository}/releases/latest");

    /// <summary>
    /// Returns the release page for <paramref name="tag"/>.
    /// </summary>
    /// <param name="tag">The release tag, including a leading <c>v</c> when the release has one.</param>
    /// <returns>The releases page for that tag.</returns>
    public static Uri Page(string tag) =>
        new($"https://github.com/{Owner}/{Repository}/releases/tag/{Uri.EscapeDataString(tag)}");
}
