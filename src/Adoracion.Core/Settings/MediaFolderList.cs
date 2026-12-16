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

using System.Text.Json;

namespace Adoracion.Core.Settings;

/// <summary>
/// Reads and writes the extra media folders. The hymns folder is not in this list.
/// </summary>
public static class MediaFolderList
{
    /// <summary>
    /// Returns the extra folders stored under <see cref="SettingKeys.MediaFolders"/>.
    /// </summary>
    /// <param name="store">The settings store.</param>
    /// <returns>The paths. A missing or unreadable value is an empty list.</returns>
    public static IReadOnlyList<string> Read(ISettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var json = store.GetSetting(SettingKeys.MediaFolders, "[]");
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            var parsed = JsonSerializer.Deserialize(json, MediaFolderJsonContext.Default.StringArray);
            if (parsed is null)
                return [];

            return parsed.Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// Stores <paramref name="folders"/> as a JSON array.
    /// </summary>
    /// <param name="store">The settings store.</param>
    /// <param name="folders">The extra folder paths. The hymns folder stays out of this list.</param>
    public static void Write(ISettingsStore store, IReadOnlyList<string> folders)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(folders);
        store.SetSetting(SettingKeys.MediaFolders, JsonSerializer.Serialize(folders.ToArray(), MediaFolderJsonContext.Default.StringArray));
    }
}
