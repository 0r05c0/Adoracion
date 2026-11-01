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
/// Reads theme metadata as text. It does not load the XAML.
/// </summary>
public static class ThemeManifestReader
{
    /// <summary>
    /// Reads the name, author, and mode. A missing name or mode returns null. A missing author is Unknown.
    /// </summary>
    /// <param name="text">The theme file text.</param>
    /// <param name="filePath">The path stored on the manifest.</param>
    /// <returns>The manifest, or null when the name or mode is missing.</returns>
    public static ThemeManifest? TryRead(string text, string filePath)
    {
        ArgumentNullException.ThrowIfNull(text);
        var name = Read(text, "ThemeName");
        var mode = Read(text, "ThemeMode");
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(mode))
            return null;

        var author = Read(text, "ThemeAuthor");
        return new ThemeManifest(name, string.IsNullOrEmpty(author) ? "Unknown" : author, ThemeModes.Parse(mode), filePath);
    }

    private static string? Read(string text, string key)
    {
        var marker = "x:Key=\"" + key + "\">";
        var start = text.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return null;

        start += marker.Length;
        var end = text.IndexOf('<', start);
        if (end < 0)
            return null;

        return text[start..end].Trim();
    }
}
