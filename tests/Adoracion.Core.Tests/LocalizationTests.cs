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
using System.IO;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Infrastructure.Localization;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks translation lookup and the saved language.
/// </summary>
public class LocalizationTests
{
    /// <summary>
    /// A known key returns its translation. A missing key and an empty catalog return the fallback.
    /// </summary>
    [Fact]
    public void Known_key_missing_key_and_empty_catalog()
    {
        var settings = new FakeSettingsStore();
        var catalog = Catalog();
        var localization = new Translations(settings, catalog);

        Assert.Equal("Play", localization.GetString("Button_Play", "Play"));
        Assert.Equal("Missing", localization.GetString("NotAKey", "Missing"));

        var empty = new Translations(settings, new Dictionary<string, IReadOnlyDictionary<string, string>>());
        Assert.Equal("Fallback", empty.GetString("Button_Play", "Fallback"));
    }

    /// <summary>
    /// Changing language notifies listeners and is the language loaded on the next start.
    /// </summary>
    [Fact]
    public void Language_change_is_persisted_through_the_settings_fake()
    {
        var settings = new FakeSettingsStore();
        var first = new Translations(settings, Catalog());
        var notified = 0;
        first.LanguageChanged += (_, _) => notified++;

        first.SetLanguage("es");

        Assert.Equal(1, notified);
        Assert.Equal("es", first.Language);
        Assert.Equal("Reproducir", first.GetString("Button_Play", "Play"));
        Assert.Equal("es", settings.GetSetting(SettingKeys.Language, "en"));

        var next = new Translations(settings, Catalog());
        Assert.Equal("es", next.Language);
        Assert.Equal("Reproducir", next.GetString("Button_Play", "Play"));
    }

    /// <summary>
    /// The shipped Languages.json file loads through the catalog loader.
    /// </summary>
    [Fact]
    public void Loader_reads_the_shipped_catalog()
    {
        var root = FindRepositoryRoot();
        var catalog = LanguageCatalogLoader.Load(Path.Combine(root, "resources", "Languages.json"));
        var localization = new Translations(new FakeSettingsStore(), catalog);

        Assert.Equal("Play", localization.GetString("Button_Play", "missing"));
    }

    /// <summary>
    /// Every shipped language has the library right-click label from the WPF catalog.
    /// </summary>
    [Fact]
    public void Every_language_has_the_open_in_explorer_menu()
    {
        var root = FindRepositoryRoot();
        var catalog = LanguageCatalogLoader.Load(Path.Combine(root, "resources", "Languages.json"));
        Assert.NotEmpty(catalog);

        foreach (var (code, table) in catalog)
        {
            Assert.True(table.TryGetValue("Menu_OpenInExplorer", out var text), code);
            if (WpfOpenInExplorer.TryGetValue(code, out var expected))
                Assert.Equal(expected, text);
            else
                Assert.False(string.IsNullOrWhiteSpace(text));
        }
    }

    private static readonly Dictionary<string, string> WpfOpenInExplorer = new()
    {
        ["en"] = "Open in Explorer",
        ["es"] = "Abrir en Explorador",
        ["pt"] = "Abrir no Explorador",
        ["it"] = "Apri in Esplora File",
        ["ru"] = "Открыть в проводнике",
        ["ja"] = "エクスプローラーで開く"
    };

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalog() =>
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string> { ["Button_Play"] = "Play" },
            ["es"] = new Dictionary<string, string> { ["Button_Play"] = "Reproducir" }
        };

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }
}
