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
using Adoracion.Core.Settings;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Stores settings in memory for tests.
/// </summary>
public sealed class FakeSettingsStore : ISettingsStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <summary>
    /// Occurs after a setting value changes.
    /// </summary>
    public event EventHandler<SettingChangedEventArgs>? SettingChanged;

    /// <summary>
    /// Returns the stored value, or <paramref name="defaultValue"/> when the key is missing.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="defaultValue">The value used when the key has no row.</param>
    /// <returns>The stored value, or the default.</returns>
    public string GetSetting(string key, string defaultValue = "")
    {
        if (string.IsNullOrEmpty(key))
            return defaultValue;

        return _values.TryGetValue(key, out var value) ? value : defaultValue;
    }

    /// <summary>
    /// Stores <paramref name="value"/> for <paramref name="key"/> and notifies listeners when it changes.
    /// </summary>
    /// <param name="key">The setting key. An empty key is ignored.</param>
    /// <param name="value">The new value.</param>
    public void SetSetting(string key, string value)
    {
        if (string.IsNullOrEmpty(key))
            return;

        var stored = value ?? string.Empty;
        if (_values.TryGetValue(key, out var existing) && existing == stored)
            return;

        _values[key] = stored;
        SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
    }
}
