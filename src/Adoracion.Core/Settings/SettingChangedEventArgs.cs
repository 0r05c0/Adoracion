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

namespace Adoracion.Core.Settings;

/// <summary>
/// Describes a setting whose stored value changed.
/// </summary>
public sealed class SettingChangedEventArgs : EventArgs
{
    /// <summary>
    /// Creates event data for <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The setting that changed.</param>
    public SettingChangedEventArgs(string key)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
    }

    /// <summary>
    /// Gets the setting key.
    /// </summary>
    public string Key { get; }
}
