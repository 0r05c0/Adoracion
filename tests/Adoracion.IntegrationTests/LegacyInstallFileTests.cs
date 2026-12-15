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
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Favorites;
using Adoracion.Infrastructure.Playlists;
using Adoracion.Infrastructure.Settings;
using Adoracion.Infrastructure.Storage;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Removes legacy database files and UserSettings.json after they have been copied into a temp app-data folder.
/// </summary>
public class LegacyInstallFileTests
{
    private static readonly MediaPathComparer WindowsPaths = new(ignoreCase: true);

    /// <summary>
    /// A legacy database is copied into app data and the source file is removed.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("playlists")]
    [InlineData("favorites")]
    public void Copy_then_the_source_is_gone(string database)
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var legacyFile = Seed(database, legacyDirectory.Path, "legacy");

        Open(database, appData.Path, legacyFile);

        Assert.False(File.Exists(legacyFile));
        Assert.True(File.Exists(Path.Combine(appData.Path, Path.GetFileName(legacyFile))));
        Assert.Equal("legacy", ReadMarker(database, appData.Path));
    }

    /// <summary>
    /// A leftover that matches the existing app-data file byte for byte is removed.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("playlists")]
    [InlineData("favorites")]
    public void An_identical_leftover_is_removed(string database)
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var destination = Seed(database, appData.Path, "kept");
        var legacyFile = Path.Combine(legacyDirectory.Path, Path.GetFileName(destination));
        File.Copy(destination, legacyFile);

        Open(database, appData.Path, legacyFile);

        Assert.False(File.Exists(legacyFile));
        Assert.True(File.Exists(destination));
        Assert.Equal("kept", ReadMarker(database, appData.Path));
    }

    /// <summary>
    /// A leftover that differs from the existing app-data file stays beside the executable.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("playlists")]
    [InlineData("favorites")]
    public void A_different_leftover_stays(string database)
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        Seed(database, appData.Path, "kept");
        var legacyFile = Seed(database, legacyDirectory.Path, "other");

        Open(database, appData.Path, legacyFile);

        Assert.True(File.Exists(legacyFile));
        Assert.Equal("kept", ReadMarker(database, appData.Path));
    }

    /// <summary>
    /// The app-data file is not deleted when the legacy path names that same file.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("playlists")]
    [InlineData("favorites")]
    public void The_same_path_is_not_deleted(string database)
    {
        using var appData = new TemporaryFolder();
        var file = Seed(database, appData.Path, "kept");
        var aliased = Path.Combine(appData.Path, ".", Path.GetFileName(file));

        Open(database, appData.Path, aliased);

        Assert.True(File.Exists(file));
        Assert.Equal("kept", ReadMarker(database, appData.Path));
    }

    /// <summary>
    /// A locked or unwritable legacy file does not throw, and the app-data database still opens.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("playlists")]
    [InlineData("favorites")]
    public void A_locked_or_failing_delete_does_not_throw(string database)
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var destination = Seed(database, appData.Path, "kept");
        var legacyFile = Path.Combine(legacyDirectory.Path, Path.GetFileName(destination));
        File.Copy(destination, legacyFile);

        using (new BlockedDelete(legacyDirectory.Path, legacyFile))
        {
            Open(database, appData.Path, legacyFile);
            Assert.True(File.Exists(legacyFile));
            Assert.True(File.Exists(destination));
            Assert.Equal("kept", ReadMarker(database, appData.Path));
        }
    }

    /// <summary>
    /// UserSettings.json is removed after its keys are imported, including when the database already existed.
    /// </summary>
    [Fact]
    public void Imported_user_settings_json_is_removed()
    {
        using var install = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var jsonPath = Path.Combine(install.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.Language] = "es"
        }));

        var store = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);
        Assert.Equal("es", store.GetSetting(SettingKeys.Language, "en"));
        Assert.False(File.Exists(jsonPath));
        Assert.True(File.Exists(store.DatabasePath));

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.Language] = "fr"
        }));
        var reopened = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);
        Assert.Equal("es", reopened.GetSetting(SettingKeys.Language, "en"));
        Assert.False(File.Exists(jsonPath));
    }

    /// <summary>
    /// A JSON file that cannot be imported is left in place.
    /// </summary>
    [Fact]
    public void Invalid_user_settings_json_stays()
    {
        using var install = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var jsonPath = Path.Combine(install.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, "{not json");

        var store = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);

        Assert.True(File.Exists(jsonPath));
        Assert.True(File.Exists(store.DatabasePath));
        Assert.Equal("en", store.GetSetting(SettingKeys.Language, "en"));
    }

    /// <summary>
    /// Passing the database path as UserSettings.json does not delete the database.
    /// </summary>
    [Fact]
    public void The_json_path_is_not_deleted_when_it_is_the_database()
    {
        using var appData = new TemporaryFolder();
        var store = new SqliteSettingsStore(appData.Path);
        store.SetSetting(SettingKeys.Language, "es");
        var aliased = Path.Combine(appData.Path, ".", "settings.db");

        var again = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: aliased);

        Assert.True(File.Exists(store.DatabasePath));
        Assert.Equal("es", again.GetSetting(SettingKeys.Language, "en"));
    }

    /// <summary>
    /// A locked or unwritable UserSettings.json does not throw, and the imported database still opens.
    /// </summary>
    [Fact]
    public void A_locked_or_failing_json_delete_does_not_throw()
    {
        using var install = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var jsonPath = Path.Combine(install.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.Language] = "es"
        }));

        using (new BlockedDelete(install.Path, jsonPath))
        {
            var store = new SqliteSettingsStore(appData.Path, userSettingsJsonPath: jsonPath);
            Assert.Equal("es", store.GetSetting(SettingKeys.Language, "en"));
            Assert.True(File.Exists(jsonPath));
            Assert.True(File.Exists(store.DatabasePath));
        }
    }

    /// <summary>
    /// The hymns folder, an extra media folder, and files under a Music tree beside the executable stay.
    /// </summary>
    [Fact]
    public void Hymns_extra_folders_and_music_files_stay()
    {
        using var install = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var settings = new SqliteSettingsStore(install.Path);
        settings.SetSetting(SettingKeys.Language, "es");
        var playlists = new SqlitePlaylistStore(install.Path);
        playlists.Save("Sunday", [new MediaFile { Name = "a.mp3", FilePath = "a.mp3" }]);
        var favorites = new SqliteFavoriteStore(install.Path, WindowsPaths);
        favorites.Add(@"D:\Hymn.mp3");

        var jsonPath = Path.Combine(install.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.ThemeMode] = "Dark"
        }));

        var hymn = Path.Combine(install.Path, "Hymns", "song.mp3");
        var extra = Path.Combine(install.Path, "Extra", "clip.mp4");
        var music = Path.Combine(install.Path, "Music", "Adoracion", "track.mp3");
        WriteByte(hymn, 1);
        WriteByte(extra, 2);
        WriteByte(music, 3);

        var movedSettings = new SqliteSettingsStore(
            appData.Path,
            Path.Combine(install.Path, "settings.db"),
            jsonPath);
        var movedPlaylists = new SqlitePlaylistStore(appData.Path, Path.Combine(install.Path, "playlists.db"));
        var movedFavorites = new SqliteFavoriteStore(
            appData.Path,
            WindowsPaths,
            Path.Combine(install.Path, "favorites.db"));

        Assert.False(File.Exists(Path.Combine(install.Path, "settings.db")));
        Assert.False(File.Exists(Path.Combine(install.Path, "playlists.db")));
        Assert.False(File.Exists(Path.Combine(install.Path, "favorites.db")));
        Assert.False(File.Exists(jsonPath));
        Assert.True(Directory.Exists(Path.Combine(install.Path, "Hymns")));
        Assert.True(Directory.Exists(Path.Combine(install.Path, "Extra")));
        Assert.True(Directory.Exists(Path.Combine(install.Path, "Music")));
        Assert.True(File.Exists(hymn));
        Assert.True(File.Exists(extra));
        Assert.True(File.Exists(music));
        Assert.Equal("es", movedSettings.GetSetting(SettingKeys.Language, "en"));
        Assert.Equal("Dark", movedSettings.GetSetting(SettingKeys.ThemeMode, "Light"));
        Assert.Equal("Sunday", Assert.Single(movedPlaylists.ListNames()));
        Assert.True(movedFavorites.Contains(@"D:\Hymn.mp3"));
    }

    /// <summary>
    /// A database or UserSettings.json that lives inside the hymns folder is copied or imported and then left there.
    /// </summary>
    [Fact]
    public void A_file_inside_the_hymns_folder_is_not_deleted()
    {
        using var install = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var hymns = Path.Combine(install.Path, "Hymns");
        Directory.CreateDirectory(hymns);
        var legacy = new SqliteSettingsStore(hymns);
        legacy.SetSetting(SettingKeys.Language, "es");
        var song = Path.Combine(hymns, "song.mp3");
        File.WriteAllBytes(song, [1]);
        var jsonPath = Path.Combine(hymns, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.ThemeMode] = "Dark"
        }));

        var store = new SqliteSettingsStore(appData.Path, legacy.DatabasePath, jsonPath);

        Assert.Equal("es", store.GetSetting(SettingKeys.Language, "en"));
        Assert.Equal("Dark", store.GetSetting(SettingKeys.ThemeMode, "Light"));
        Assert.True(File.Exists(legacy.DatabasePath));
        Assert.True(File.Exists(jsonPath));
        Assert.True(File.Exists(song));
        Assert.True(Directory.Exists(hymns));
    }

    /// <summary>
    /// A legacy file under Music is copied and then left in place. The test uses a temporary Music root.
    /// </summary>
    [Fact]
    public void A_file_under_music_is_not_deleted()
    {
        using var music = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var legacyDirectory = Path.Combine(music.Path, "install");
        Directory.CreateDirectory(legacyDirectory);
        var legacy = new SqliteSettingsStore(legacyDirectory);
        legacy.SetSetting(SettingKeys.Language, "es");

        var destination = Path.Combine(appData.Path, "settings.db");
        LegacyInstallFile.CopyDatabaseOnce(destination, legacy.DatabasePath, music.Path);
        Assert.True(File.Exists(legacy.DatabasePath));
        Assert.Equal("es", new SqliteSettingsStore(appData.Path).GetSetting(SettingKeys.Language, "en"));

        var jsonPath = Path.Combine(music.Path, "UserSettings.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SettingKeys.Logging] = "false"
        }));
        LegacyInstallFile.RemoveAfterImport(destination, jsonPath, music.Path);
        Assert.True(File.Exists(jsonPath));
    }

    private static string Seed(string database, string directory, string marker)
    {
        switch (database)
        {
            case "settings":
            {
                var store = new SqliteSettingsStore(directory);
                store.SetSetting(SettingKeys.Language, marker);
                return store.DatabasePath;
            }
            case "playlists":
            {
                var store = new SqlitePlaylistStore(directory);
                store.Save(marker, [new MediaFile { Name = marker + ".mp3", FilePath = marker + ".mp3" }]);
                return store.DatabasePath;
            }
            case "favorites":
            {
                var store = new SqliteFavoriteStore(directory, WindowsPaths);
                store.Add(marker);
                return store.DatabasePath;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(database), database, "Unknown database.");
        }
    }

    private static void Open(string database, string appDataDirectory, string? legacyPath)
    {
        switch (database)
        {
            case "settings":
                _ = new SqliteSettingsStore(appDataDirectory, legacyPath);
                return;
            case "playlists":
                _ = new SqlitePlaylistStore(appDataDirectory, legacyPath);
                return;
            case "favorites":
                _ = new SqliteFavoriteStore(appDataDirectory, WindowsPaths, legacyPath);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(database), database, "Unknown database.");
        }
    }

    private static string ReadMarker(string database, string directory)
    {
        switch (database)
        {
            case "settings":
                return new SqliteSettingsStore(directory).GetSetting(SettingKeys.Language, string.Empty);
            case "playlists":
                return Assert.Single(new SqlitePlaylistStore(directory).ListNames());
            case "favorites":
                return Assert.Single(new SqliteFavoriteStore(directory, WindowsPaths).GetAll());
            default:
                throw new ArgumentOutOfRangeException(nameof(database), database, "Unknown database.");
        }
    }

    private static void WriteByte(string path, byte content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllBytes(path, [content]);
    }

    /// <summary>
    /// Stops delete of one file. Windows holds it open. Linux removes write permission from its directory.
    /// </summary>
    private sealed class BlockedDelete : IDisposable
    {
        private readonly string _directory;
        private readonly UnixFileMode _previous;
        private readonly FileStream? _lock;
        private readonly bool _restoreMode;

        public BlockedDelete(string directory, string file)
        {
            _directory = directory;
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                _previous = File.GetUnixFileMode(directory);
                File.SetUnixFileMode(
                    directory,
                    UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                _restoreMode = true;
                _lock = null;
                return;
            }

            _previous = default;
            _restoreMode = false;
            _lock = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public void Dispose()
        {
            _lock?.Dispose();
            if (_restoreMode && (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
                File.SetUnixFileMode(_directory, _previous);
        }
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
