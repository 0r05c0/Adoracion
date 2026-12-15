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
using Adoracion.Core.Media;
using Adoracion.Infrastructure.Playlists;
using Microsoft.Data.Sqlite;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Checks playlists.db, including replace, delete, migration, and a one-time copy.
/// </summary>
public class SqlitePlaylistStoreTests
{
    /// <summary>
    /// Items stay in saved order, a later save replaces them, and delete removes the items.
    /// </summary>
    [Fact]
    public void Order_replace_and_delete_cascade()
    {
        using var appData = new TemporaryFolder();
        var store = new SqlitePlaylistStore(appData.Path);
        store.Save("Sunday",
        [
            new MediaFile { Name = "a.mp3", FilePath = @"C:\a.mp3", Duration = "01:00" },
            new MediaFile { Name = "b.mp3", FilePath = @"C:\b.mp3", Duration = "02:00" }
        ]);

        Assert.Equal(Path.Combine(appData.Path, "playlists.db"), store.DatabasePath);
        Assert.Equal(new[] { "a.mp3", "b.mp3" }, Names(store.Load("Sunday")));

        store.Save("Sunday", [new MediaFile { Name = "only.mp3", FilePath = @"C:\only.mp3" }]);
        Assert.True(store.Exists("Sunday"));
        Assert.Equal(new[] { "only.mp3" }, Names(store.Load("Sunday")));

        store.Delete("Sunday");
        Assert.False(store.Exists("Sunday"));
        Assert.Empty(store.Load("Sunday"));
    }

    /// <summary>
    /// A database that keyed items by playlist name still loads in sort order after migration.
    /// </summary>
    [Fact]
    public void Migrates_a_name_keyed_database()
    {
        using var appData = new TemporaryFolder();
        CreateNameKeyedDatabase(Path.Combine(appData.Path, "playlists.db"));

        var store = new SqlitePlaylistStore(appData.Path);
        var items = store.Load("Sunday");

        Assert.Equal(new[] { "a.mp3", "b.mp3" }, Names(items));
        Assert.Equal(@"C:\a.mp3", items[0].FilePath);
        Assert.Equal("01:00", items[0].Duration);
    }

    /// <summary>
    /// An old playlists.db beside the executable is copied once, then migrated, and that old file is removed.
    /// </summary>
    [Fact]
    public void Copies_a_legacy_database_once()
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        CreateNameKeyedDatabase(Path.Combine(legacyDirectory.Path, "playlists.db"));

        var legacyFile = Path.Combine(legacyDirectory.Path, "playlists.db");
        var store = new SqlitePlaylistStore(appData.Path, legacyFile);
        Assert.Equal(new[] { "a.mp3", "b.mp3" }, Names(store.Load("Sunday")));
        Assert.False(File.Exists(legacyFile));
        store.Save("Sunday", [new MediaFile { Name = "kept.mp3" }]);

        using var replacementDirectory = new TemporaryFolder();
        var replacementFile = Path.Combine(replacementDirectory.Path, "playlists.db");
        CreateNameKeyedDatabase(replacementFile);
        var reopened = new SqlitePlaylistStore(appData.Path, replacementFile);
        Assert.Equal(new[] { "kept.mp3" }, Names(reopened.Load("Sunday")));
        Assert.True(File.Exists(replacementFile));
    }

    private static string[] Names(IReadOnlyList<MediaFile> items) =>
        items.Select(item => item.Name ?? string.Empty).ToArray();

    private static void CreateNameKeyedDatabase(string path)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE Playlists (Name TEXT PRIMARY KEY);
            CREATE TABLE PlaylistItems (
                PlaylistName TEXT,
                FileName TEXT,
                FilePath TEXT,
                Duration TEXT,
                SortOrder INTEGER
            );
            INSERT INTO Playlists (Name) VALUES ('Sunday');
            INSERT INTO PlaylistItems (PlaylistName, FileName, FilePath, Duration, SortOrder)
            VALUES ('Sunday', 'b.mp3', 'C:\b.mp3', '02:00', 1);
            INSERT INTO PlaylistItems (PlaylistName, FileName, FilePath, Duration, SortOrder)
            VALUES ('Sunday', 'a.mp3', 'C:\a.mp3', '01:00', 0);
            """;
        command.ExecuteNonQuery();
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
