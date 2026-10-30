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

namespace Adoracion.Core.Settings;

/// <summary>
/// Reads and writes operator settings. Another database is a new adapter, not a change to this type.
/// </summary>
public interface ISettingsStore
{
    /// <summary>
    /// Occurs after a setting value changes.
    /// </summary>
    event EventHandler<SettingChangedEventArgs>? SettingChanged;

    /// <summary>
    /// Returns the stored value, or <paramref name="defaultValue"/> when the key is missing.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="defaultValue">The value used when the key has no row.</param>
    /// <returns>The stored value, or the default.</returns>
    string GetSetting(string key, string defaultValue = "");

    /// <summary>
    /// Stores <paramref name="value"/> for <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The setting key. An empty key is ignored.</param>
    /// <param name="value">The new value.</param>
    void SetSetting(string key, string value);
}
