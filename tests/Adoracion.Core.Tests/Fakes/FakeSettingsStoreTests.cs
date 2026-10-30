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

using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Checks the in-memory settings store.
/// </summary>
public class FakeSettingsStoreTests
{
    /// <summary>
    /// A missing key returns the default, and a set value is returned and announced.
    /// </summary>
    [Fact]
    public void Set_get_default_and_notifies()
    {
        var store = new FakeSettingsStore();
        string? changed = null;
        store.SettingChanged += (_, args) => changed = args.Key;

        Assert.Equal("Light", store.GetSetting(SettingKeys.ThemeMode, "Light"));

        store.SetSetting(SettingKeys.ThemeMode, "Dark");

        Assert.Equal("Dark", store.GetSetting(SettingKeys.ThemeMode, "Light"));
        Assert.Equal(SettingKeys.ThemeMode, changed);
    }
}
