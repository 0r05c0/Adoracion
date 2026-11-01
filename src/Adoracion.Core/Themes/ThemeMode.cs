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

namespace Adoracion.Core.Themes;

/// <summary>
/// The two built-in appearances. An unknown saved value is dark.
/// </summary>
public enum ThemeMode
{
    /// <summary>The dark base theme.</summary>
    Dark,

    /// <summary>The light override.</summary>
    Light
}

/// <summary>
/// Reads a saved mode string.
/// </summary>
public static class ThemeModes
{
    /// <summary>
    /// Parses <paramref name="text"/>. Only "Light" selects light. Everything else is dark.
    /// </summary>
    /// <param name="text">The saved mode.</param>
    /// <returns>The mode.</returns>
    public static ThemeMode Parse(string? text) =>
        string.Equals(text?.Trim(), nameof(ThemeMode.Light), StringComparison.OrdinalIgnoreCase)
            ? ThemeMode.Light
            : ThemeMode.Dark;
}
