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
using Adoracion.Core.Library;
using Adoracion.Infrastructure.Favorites;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Checks favorites.db, including case and a one-time copy.
/// </summary>
public class SqliteFavoriteStoreTests
{
    private readonly MediaPathComparer _windowsPaths = new(ignoreCase: true);

    /// <summary>
    /// The same path with different case is one favorite, and the file stays under app data.
    /// </summary>
    [Fact]
    public void Case_insensitive_round_trip_uses_app_data()
    {
        using var appData = new TemporaryFolder();
        var store = new SqliteFavoriteStore(appData.Path, _windowsPaths);

        store.Add(@"C:\Track.mp3");
        store.Add(@"c:\track.mp3");

        Assert.Equal(Path.Combine(appData.Path, "favorites.db"), store.DatabasePath);
        Assert.Single(store.GetAll());
        Assert.True(store.Contains(@"C:\TRACK.mp3"));

        var reopened = new SqliteFavoriteStore(appData.Path, _windowsPaths);
        Assert.True(reopened.Contains(@"c:\track.mp3"));
    }

    /// <summary>
    /// An old favorites.db beside the executable is copied only when the app-data file is absent, and that old file is removed.
    /// </summary>
    [Fact]
    public void Copies_a_legacy_database_once()
    {
        using var legacyDirectory = new TemporaryFolder();
        using var appData = new TemporaryFolder();
        var legacy = new SqliteFavoriteStore(legacyDirectory.Path, _windowsPaths);
        legacy.Add(@"D:\Hymn.mp3");

        var store = new SqliteFavoriteStore(appData.Path, _windowsPaths, legacy.DatabasePath);
        Assert.True(store.Contains(@"d:\hymn.mp3"));
        Assert.False(File.Exists(legacy.DatabasePath));
        store.Add(@"D:\Other.mp3");

        using var replacementDirectory = new TemporaryFolder();
        var replacement = new SqliteFavoriteStore(replacementDirectory.Path, _windowsPaths);
        replacement.Add(@"E:\New.mp3");

        var reopened = new SqliteFavoriteStore(appData.Path, _windowsPaths, replacement.DatabasePath);
        Assert.True(reopened.Contains(@"D:\Hymn.mp3"));
        Assert.True(reopened.Contains(@"D:\Other.mp3"));
        Assert.False(reopened.Contains(@"E:\New.mp3"));
        Assert.True(File.Exists(replacement.DatabasePath));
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
