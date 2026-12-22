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
using Adoracion.Core.Media;

namespace Adoracion.Core.Library;

/// <summary>
/// Lists media files in the hymns folder and any extra folders, and caches the result. A test can stall the scan by overriding <see cref="Scan"/>.
/// </summary>
public class HymnLibraryScanner
{
    private readonly Dictionary<string, IReadOnlyList<MediaFile>> _cache;
    private readonly object _gate = new();

    /// <summary>
    /// Creates a scanner that treats paths as equal with <paramref name="comparer"/>.
    /// </summary>
    /// <param name="comparer">The path comparer shared with favorites.</param>
    public HymnLibraryScanner(MediaPathComparer comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        _cache = new Dictionary<string, IReadOnlyList<MediaFile>>(comparer);
    }

    /// <summary>
    /// Returns media files under <paramref name="folders"/>, including subfolders.
    /// </summary>
    /// <param name="folders">The folders to scan. Missing and inaccessible folders are skipped.</param>
    /// <returns>The media files. Hidden and system files are omitted.</returns>
    public virtual IReadOnlyList<MediaFile> Scan(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        lock (_gate)
        {
            var found = new List<MediaFile>();
            var seen = new HashSet<string>(_cache.Comparer);
            foreach (var folder in folders)
            {
                if (string.IsNullOrWhiteSpace(folder))
                    continue;

                foreach (var file in ScanFolder(folder))
                {
                    if (file.FilePath is null || !seen.Add(file.FilePath))
                        continue;

                    found.Add(file);
                }
            }

            return found;
        }
    }

    /// <summary>
    /// Drops the cached listing for <paramref name="folder"/>, or for every folder when it is empty.
    /// </summary>
    /// <param name="folder">The folder to rescan. Null or empty clears the whole cache.</param>
    public void Invalidate(string? folder = null)
    {
        lock (_gate)
        {
            if (string.IsNullOrEmpty(folder))
            {
                _cache.Clear();
                return;
            }

            _cache.Remove(folder);
        }
    }

    private IReadOnlyList<MediaFile> ScanFolder(string folder)
    {
        if (_cache.TryGetValue(folder, out var cached))
            return cached;

        var files = ReadFolder(folder);
        _cache[folder] = files;
        return files;
    }

    private static IReadOnlyList<MediaFile> ReadFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return [];

        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
            };

            var files = new List<MediaFile>();
            foreach (var path in Directory.EnumerateFiles(folder, "*", options))
            {
                var type = MediaClassifier.DetermineMediaType(path);
                if (type == MediaType.Unknown)
                    continue;

                files.Add(new MediaFile
                {
                    FilePath = path,
                    Name = Path.GetFileName(path),
                    Type = type
                });
            }

            return files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
