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
using Adoracion.Core.Library;

namespace Adoracion.Infrastructure.Storage;

/// <summary>
/// Copies a legacy database into app data and removes the old file when that is safe.
/// </summary>
internal static class LegacyInstallFile
{
    /// <summary>
    /// Copies <paramref name="legacyPath"/> onto <paramref name="destinationPath"/> when the destination is missing.
    /// Deletes the legacy file after that copy, or when an existing destination is byte-identical.
    /// The same path, a file inside the hymns folder, and a file under Music are not deleted. A failed delete is ignored.
    /// </summary>
    /// <param name="destinationPath">The app-data database path.</param>
    /// <param name="legacyPath">The old file beside the executable, or null.</param>
    /// <param name="musicRoot">The Music directory. Null uses the OS Music folder. Tests pass a temporary root.</param>
    internal static void CopyDatabaseOnce(string destinationPath, string? legacyPath, string? musicRoot = null)
    {
        if (!TryGetLegacyFile(destinationPath, legacyPath, out var destinationFull, out var legacyFull))
            return;

        if (!File.Exists(destinationFull))
        {
            File.Copy(legacyFull, destinationFull);
            if (File.Exists(destinationFull))
                TryDelete(legacyFull, musicRoot);
            return;
        }

        if (SameBytes(legacyFull, destinationFull))
            TryDelete(legacyFull, musicRoot);
    }

    /// <summary>
    /// Deletes <paramref name="legacyPath"/> after a finished import when the app-data file exists and the paths differ.
    /// A file inside the hymns folder or under Music is left in place. A failed delete is ignored.
    /// </summary>
    /// <param name="appDataFilePath">The app-data database that received the import.</param>
    /// <param name="legacyPath">The imported file, or null.</param>
    /// <param name="musicRoot">The Music directory. Null uses the OS Music folder. Tests pass a temporary root.</param>
    internal static void RemoveAfterImport(string appDataFilePath, string? legacyPath, string? musicRoot = null)
    {
        if (!TryGetLegacyFile(appDataFilePath, legacyPath, out var appDataFull, out var legacyFull))
            return;

        if (!File.Exists(appDataFull))
            return;

        TryDelete(legacyFull, musicRoot);
    }

    /// <summary>
    /// Returns whether <paramref name="left"/> and <paramref name="right"/> are the same file path.
    /// </summary>
    /// <param name="left">A file path.</param>
    /// <param name="right">Another file path.</param>
    /// <returns>True when both paths name one file.</returns>
    internal static bool IsSameFile(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryGetLegacyFile(
        string appDataFilePath,
        string? legacyPath,
        out string appDataFull,
        out string legacyFull)
    {
        appDataFull = string.Empty;
        legacyFull = string.Empty;
        if (string.IsNullOrWhiteSpace(legacyPath))
            return false;

        appDataFull = Path.GetFullPath(appDataFilePath);
        legacyFull = Path.GetFullPath(legacyPath);
        if (string.Equals(appDataFull, legacyFull, StringComparison.OrdinalIgnoreCase))
            return false;

        return File.Exists(legacyFull);
    }

    private static void TryDelete(string fullPath, string? musicRoot)
    {
        if (Directory.Exists(fullPath) || IsProtected(fullPath, musicRoot))
            return;

        try
        {
            File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A locked or read-only leftover must not stop startup. The app-data database is already in place.
        }
    }

    private static bool IsProtected(string fullPath, string? musicRoot)
    {
        if (IsInsideHymnsFolder(fullPath))
            return true;

        var music = musicRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        return IsUnderDirectory(fullPath, music);
    }

    private static bool IsInsideHymnsFolder(string fullPath)
    {
        var directory = Path.GetDirectoryName(fullPath);
        while (!string.IsNullOrEmpty(directory))
        {
            if (string.Equals(Path.GetFileName(directory), HymnLibraryLocation.LegacyFolderName, StringComparison.OrdinalIgnoreCase))
                return true;

            var parent = Path.GetDirectoryName(directory);
            if (string.Equals(parent, directory, StringComparison.OrdinalIgnoreCase))
                break;

            directory = parent;
        }

        return false;
    }

    private static bool IsUnderDirectory(string fullPath, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return false;

        var root = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var pathRoot = Path.GetPathRoot(root)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (root.Length == 0 || string.Equals(root, pathRoot, StringComparison.OrdinalIgnoreCase))
            return false;

        var prefix = root + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns whether the two files have the same bytes. A file that cannot be read is treated as different so it is left in place.
    /// </summary>
    private static bool SameBytes(string leftPath, string rightPath)
    {
        try
        {
            var leftInfo = new FileInfo(leftPath);
            var rightInfo = new FileInfo(rightPath);
            if (leftInfo.Length != rightInfo.Length)
                return false;

            var left = File.ReadAllBytes(leftPath);
            var right = File.ReadAllBytes(rightPath);
            return left.AsSpan().SequenceEqual(right);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
