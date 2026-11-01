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
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Splash status text comes from the language catalog and falls back when a key is missing.
/// </summary>
public class SplashViewModelTests
{
    /// <summary>
    /// The progress bar starts moving, a known key is translated, and a missing key uses its default.
    /// </summary>
    [Fact]
    public void Status_uses_the_catalog_and_falls_back()
    {
        var catalog = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["Splash_InitUI"] = "Initializing interface...",
                ["Splash_Hymns"] = "Loading hymn files..."
            }
        };
        var splash = new SplashViewModel(new Translations(new FakeSettingsStore(), catalog));

        Assert.True(splash.IsBusy);
        Assert.Equal("Initializing interface...", splash.StatusText);

        splash.SetStatus("Splash_Hymns");
        Assert.Equal("Loading hymn files...", splash.StatusText);

        splash.SetStatus("Splash_Missing");
        Assert.Equal("Splash_Missing", splash.StatusText);
    }
}
