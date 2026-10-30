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
using System.IO;

namespace Adoracion.Infrastructure.Settings;

/// <summary>
/// Locates the OS app-data directory for Adoracion databases.
/// </summary>
public static class AppDataLocation
{
    /// <summary>
    /// Gets the folder name under the OS app-data directory.
    /// </summary>
    public const string FolderName = "Adoracion";

    /// <summary>
    /// Gets the directory that holds settings.db, playlists.db, and favorites.db.
    /// </summary>
    /// <returns>A path under the local application data folder.</returns>
    public static string GetDirectory()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, FolderName);
    }
}
