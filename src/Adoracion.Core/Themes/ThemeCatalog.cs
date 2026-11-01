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
using Adoracion.Core;
using Adoracion.Core.Interfaces;

namespace Adoracion.Core.Themes;

/// <summary>
/// Finds user themes by reading metadata. It does not parse the XAML.
/// </summary>
public sealed class ThemeCatalog
{
    private readonly ILoggingService _logger;

    /// <summary>
    /// Creates the catalog.
    /// </summary>
    /// <param name="logger">Receives files that cannot be read.</param>
    public ThemeCatalog(ILoggingService logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Lists every readable theme under <paramref name="roots"/>. A missing root is skipped.
    /// The first file for a name and mode wins, in natural path order.
    /// </summary>
    /// <param name="roots">Theme folders. Each child folder can hold axaml files.</param>
    /// <returns>The themes that have a name and a mode.</returns>
    public IReadOnlyList<ThemeManifest> Discover(IEnumerable<string> roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var files = new List<string>();
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                continue;

            foreach (var folder in Directory.GetDirectories(root))
            {
                foreach (var file in Directory.GetFiles(folder, "*.axaml"))
                    files.Add(file);
            }
        }

        files.Sort(new NaturalStringComparer());
        var found = new List<ThemeManifest>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception ex)
            {
                _logger.Log("Could not read theme " + file + ": " + ex.Message);
                continue;
            }

            var manifest = ThemeManifestReader.TryRead(text, file);
            if (manifest is null)
                continue;

            if (!seen.Add(manifest.Name + "\n" + manifest.Mode))
                continue;

            found.Add(manifest);
        }

        return found;
    }
}
