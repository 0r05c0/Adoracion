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
using System.IO;
using System.Linq;

namespace Adoracion.Core.Library;

/// <summary>
/// Chooses the hymns folder: a legacy folder beside the app when it already has files, otherwise Adoracion under Music.
/// </summary>
public sealed class HymnLibraryLocation
{
    /// <summary>
    /// Gets the file written when the Music library folder is created.
    /// </summary>
    public const string PlaceholderFileName = "add_media_here.txt";

    /// <summary>
    /// Gets the folder name under the user's Music directory.
    /// </summary>
    public const string MusicFolderName = "Adoracion";

    /// <summary>
    /// Gets the legacy folder name beside the executable.
    /// </summary>
    public const string LegacyFolderName = "Hymns";

    /// <summary>
    /// Returns the legacy hymns folder next to <paramref name="installDirectory"/>.
    /// </summary>
    /// <param name="installDirectory">The directory that contains the executable.</param>
    /// <returns>The legacy folder path.</returns>
    public static string LegacyFolder(string installDirectory) =>
        Path.Combine(installDirectory, LegacyFolderName);

    /// <summary>
    /// Returns the library folder to scan.
    /// </summary>
    /// <param name="musicRoot">The user's Music directory. Tests pass a temporary root.</param>
    /// <param name="legacyFolder">The legacy Hymns folder, or null when there is none.</param>
    /// <param name="canWrite">Checks whether the legacy folder can be written. Tests pass a fake.</param>
    /// <param name="savedFolder">A path the operator saved. An empty or unreadable value is ignored.</param>
    /// <returns>The saved folder when one is stored; otherwise the legacy folder when it has files and is writable; otherwise the Music library.</returns>
    public string Resolve(string musicRoot, string? legacyFolder, Func<string, bool>? canWrite = null, string? savedFolder = null)
    {
        if (string.IsNullOrWhiteSpace(musicRoot))
            throw new ArgumentException("The music root is required.", nameof(musicRoot));

        if (TrySavedFolder(savedFolder, out var saved))
            return saved;

        var writable = canWrite ?? CanWrite;
        if (LegacyHasFiles(legacyFolder, writable))
            return legacyFolder!;

        var library = Path.Combine(musicRoot, MusicFolderName);
        if (!Directory.Exists(library))
        {
            Directory.CreateDirectory(library);
            var placeholder = Path.Combine(library, PlaceholderFileName);
            File.WriteAllText(placeholder, "Add media files to this folder." + Environment.NewLine);
        }

        return library;
    }

    private static bool TrySavedFolder(string? savedFolder, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(savedFolder))
            return false;

        var trimmed = savedFolder.Trim();
        if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;

        try
        {
            path = Path.GetFullPath(trimmed);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static bool LegacyHasFiles(string? legacyFolder, Func<string, bool> canWrite)
    {
        if (string.IsNullOrWhiteSpace(legacyFolder) || !Directory.Exists(legacyFolder))
            return false;
        if (!canWrite(legacyFolder))
            return false;

        return Directory.EnumerateFiles(legacyFolder).Any();
    }

    private static bool CanWrite(string directory)
    {
        var probe = Path.Combine(directory, ".adoracion-write-probe");
        try
        {
            using (File.Create(probe, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
