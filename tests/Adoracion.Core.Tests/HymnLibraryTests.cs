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
using Adoracion.Core.Media;
using Adoracion.Core.Tests.Support;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the hymns folder choice and the library scan.
/// </summary>
public class HymnLibraryTests
{
    /// <summary>
    /// The scan keeps known media, including files in subfolders, and skips other files.
    /// </summary>
    [Fact]
    public void Scans_media_in_folders_and_subfolders()
    {
        using var root = new TempDirectory();
        var hymns = Path.Combine(root.Path, "hymns");
        var nested = Path.Combine(hymns, "sunday");
        var empty = Path.Combine(hymns, "empty");
        Directory.CreateDirectory(nested);
        Directory.CreateDirectory(empty);
        File.WriteAllText(Path.Combine(hymns, "song.mp3"), "a");
        File.WriteAllText(Path.Combine(nested, "clip.mp4"), "b");
        File.WriteAllText(Path.Combine(hymns, "notes.txt"), "c");
        var hidden = Path.Combine(hymns, "secret.mp3");
        File.WriteAllText(hidden, "d");
        File.SetAttributes(hidden, File.GetAttributes(hidden) | FileAttributes.Hidden);

        var scanner = new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true));
        var files = scanner.Scan([hymns, Path.Combine(root.Path, "missing")]);
        var names = files.Select(file => file.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("song.mp3", names);
        Assert.Contains("clip.mp4", names);
        Assert.DoesNotContain("notes.txt", names);
        Assert.Equal(MediaType.Audio, files.Single(file => file.Name == "song.mp3").Type);
        if ((File.GetAttributes(hidden) & FileAttributes.Hidden) != 0)
            Assert.DoesNotContain("secret.mp3", names);
    }

    /// <summary>
    /// A second scan uses the cache until it is invalidated.
    /// </summary>
    [Fact]
    public void Cache_hides_a_new_file_until_invalidate()
    {
        using var root = new TempDirectory();
        var hymns = Path.Combine(root.Path, "hymns");
        Directory.CreateDirectory(hymns);
        File.WriteAllText(Path.Combine(hymns, "one.mp3"), "a");

        var scanner = new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem());
        Assert.Single(scanner.Scan([hymns]));

        File.WriteAllText(Path.Combine(hymns, "two.mp3"), "b");
        Assert.Single(scanner.Scan([hymns]));

        scanner.Invalidate(hymns);
        Assert.Equal(2, scanner.Scan([hymns]).Count);
    }

    /// <summary>
    /// A legacy folder with a file is kept. An empty or unwritable one falls through to Music.
    /// </summary>
    [Fact]
    public void Legacy_folder_wins_only_when_it_has_files_and_is_writable()
    {
        using var root = new TempDirectory();
        var music = Path.Combine(root.Path, "music");
        var legacy = Path.Combine(root.Path, "Hymns");
        Directory.CreateDirectory(music);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "old.mp3"), "a");

        var location = new HymnLibraryLocation();
        Assert.Equal(legacy, location.Resolve(music, legacy, _ => true));

        var emptyLegacy = Path.Combine(root.Path, "empty-hymns");
        Directory.CreateDirectory(emptyLegacy);
        var created = location.Resolve(music, emptyLegacy, _ => true);
        Assert.Equal(Path.Combine(music, HymnLibraryLocation.MusicFolderName), created);
        Assert.True(File.Exists(Path.Combine(created, HymnLibraryLocation.PlaceholderFileName)));

        var already = Path.Combine(root.Path, "music-existing");
        var existingLibrary = Path.Combine(already, HymnLibraryLocation.MusicFolderName);
        Directory.CreateDirectory(existingLibrary);
        var kept = location.Resolve(already, emptyLegacy, _ => false);
        Assert.Equal(existingLibrary, kept);
        Assert.False(File.Exists(Path.Combine(existingLibrary, HymnLibraryLocation.PlaceholderFileName)));

        var missingLegacy = location.Resolve(music, Path.Combine(root.Path, "no-such-hymns"), _ => true);
        Assert.Equal(created, missingLegacy);
    }

    /// <summary>
    /// A saved hymns folder wins over the legacy folder and the Music library. An unreadable saved value is ignored.
    /// </summary>
    [Fact]
    public void Saved_hymns_folder_wins_when_it_is_readable()
    {
        using var root = new TempDirectory();
        var music = Path.Combine(root.Path, "music");
        var legacy = Path.Combine(root.Path, "Hymns");
        var saved = Path.Combine(root.Path, "choir-library");
        Directory.CreateDirectory(music);
        Directory.CreateDirectory(legacy);
        Directory.CreateDirectory(saved);
        File.WriteAllText(Path.Combine(legacy, "old.mp3"), "a");

        var location = new HymnLibraryLocation();
        Assert.Equal(saved, location.Resolve(music, legacy, _ => true, saved));
        Assert.Equal(legacy, location.Resolve(music, legacy, _ => true, "\0bad"));
        Assert.Equal(legacy, location.Resolve(music, legacy, _ => true, "   "));
    }
}
