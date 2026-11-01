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
using System.Linq;

namespace Adoracion.Core.Themes;

/// <summary>
/// Turns the saved theme name and mode into a file, and lists the modes a name offers.
/// </summary>
public static class ThemeSelection
{
    /// <summary>
    /// Resolves the saved settings. An empty name or "default" is the built-in theme.
    /// A custom name uses the file for the saved mode, or the other mode when that is the only file.
    /// A name with no file stays on the built-in theme. An unknown mode string is dark.
    /// </summary>
    /// <param name="savedName">The saved theme name.</param>
    /// <param name="savedMode">The saved mode.</param>
    /// <param name="catalog">Themes found on disk.</param>
    /// <returns>The choice to apply.</returns>
    public static ThemeChoice Resolve(string? savedName, string? savedMode, IReadOnlyList<ThemeManifest> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var mode = ThemeModes.Parse(savedMode);
        var name = savedName?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Equals("default", StringComparison.OrdinalIgnoreCase))
            return new ThemeChoice(mode, null);

        var same = catalog.FirstOrDefault(item => SameName(item, name) && item.Mode == mode);
        if (same is not null)
            return new ThemeChoice(same.Mode, same.FilePath);

        var other = catalog.FirstOrDefault(item => SameName(item, name));
        if (other is not null)
            return new ThemeChoice(other.Mode, other.FilePath);

        return new ThemeChoice(mode, null);
    }

    /// <summary>
    /// Returns both modes for the built-in theme. Otherwise returns the modes that name has files for.
    /// </summary>
    /// <param name="name">The theme name, or default.</param>
    /// <param name="catalog">Themes found on disk.</param>
    /// <returns>The modes the operator can pick.</returns>
    public static IReadOnlyList<ThemeMode> AvailableModes(string name, IReadOnlyList<ThemeManifest> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Equals("default", StringComparison.OrdinalIgnoreCase))
            return new[] { ThemeMode.Dark, ThemeMode.Light };

        var modes = new List<ThemeMode>();
        foreach (var mode in new[] { ThemeMode.Dark, ThemeMode.Light })
        {
            if (catalog.Any(item => SameName(item, trimmed) && item.Mode == mode))
                modes.Add(mode);
        }

        return modes;
    }

    private static bool SameName(ThemeManifest item, string name) =>
        string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase);
}
