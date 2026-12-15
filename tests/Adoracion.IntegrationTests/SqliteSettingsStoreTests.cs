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

using System.IO;
using System.Text.Json;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Settings;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Checks the SQLite settings file, including one-time import and one-time copy.
/// </summary>
public class SqliteSettingsStoreTests
{
    /// <summary>
    /// The database file is created under the app-data directory, and a value survives a reopen.
    /// </summary>
    [Fact]
    public void Round_trip_keeps_the_file_under_app_data()
    {
        using var appData = new TemporaryFolder();
        var expectedPath = Path.Combine(appData.Path, "settings.db");

        var store = new SqliteSettingsStore(appData.Path);
        Assert.Equal(expectedPath, store.DatabasePath);
        Assert.Equal("Light", store.GetSetting(SettingKeys.ThemeMode, "Light"));
        store.SetSetting(SettingKeys.ThemeMode, "Dark");

        var reopened = new SqliteSettingsStore(appData.Path);
        Assert.Equal("Dark", reopened.GetSetting(SettingKeys.ThemeMode, "Light"));

        var osAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.StartsWith(osAppData, AppDataLocation.GetDirectory(), StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(AppDataLocation.FolderName, AppDataLocation.GetDirectory(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Keys missing from the database are imported from JSON, existing rows are left alone, and the JSON file is removed.
    /// </summary>
    [Fact]
    public void Imports_json_once_per_missing_key()
    {
        using var appData = new TemporaryFolder();
        var jsonPath = Path.Combine(appData.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.ThemeMode] = "Dark",
            [SettingKeys.ThemeName] = "default"
        }));

        var store = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);
        Assert.Equal("Dark", store.GetSetting(SettingKeys.ThemeMode, "Light"));
        Assert.False(File.Exists(jsonPath));
        store.SetSetting(SettingKeys.ThemeMode, "Light");

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.ThemeMode] = "Neon",
            [SettingKeys.Logging] = "false"
        }));

        var reopened = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);
        Assert.Equal("Light", reopened.GetSetting(SettingKeys.ThemeMode, "Dark"));
        Assert.Equal("false", reopened.GetSetting(SettingKeys.Logging, "true"));
    }

    /// <summary>
    /// An old database beside the executable is copied only when the app-data file does not exist, and that copy is then removed.
    /// </summary>
    [Fact]
    public void Copies_a_legacy_database_once()
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var legacy = new SqliteSettingsStore(legacyDirectory.Path);
        legacy.SetSetting(SettingKeys.Language, "es");

        var legacyFile = Path.Combine(legacyDirectory.Path, "settings.db");
        var store = new SqliteSettingsStore(appData.Path, legacyFile);
        Assert.Equal("es", store.GetSetting(SettingKeys.Language, "en"));
        Assert.False(File.Exists(legacyFile));
        store.SetSetting(SettingKeys.Language, "en");

        using var legacyReplacement = new TemporaryFolder();
        var replacement = new SqliteSettingsStore(legacyReplacement.Path);
        replacement.SetSetting(SettingKeys.Language, "fr");
        var replacementFile = Path.Combine(legacyReplacement.Path, "settings.db");

        var reopened = new SqliteSettingsStore(appData.Path, replacementFile);
        Assert.Equal("en", reopened.GetSetting(SettingKeys.Language, "es"));
        Assert.True(File.Exists(replacementFile));
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "adoracion-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
