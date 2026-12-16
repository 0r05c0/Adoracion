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

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Adoracion.Infrastructure.Serialization;

namespace Adoracion.Infrastructure.Localization;

/// <summary>
/// Reads the language catalog from Languages.json.
/// </summary>
public static class LanguageCatalogLoader
{
    /// <summary>
    /// Loads translations from <paramref name="jsonPath"/>. A missing or unreadable file yields an empty catalog.
    /// </summary>
    /// <param name="jsonPath">The path to Languages.json.</param>
    /// <returns>A catalog keyed by language code.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Load(string jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath) || !File.Exists(jsonPath))
            return new Dictionary<string, IReadOnlyDictionary<string, string>>();

        try
        {
            var raw = JsonSerializer.Deserialize(
                File.ReadAllText(jsonPath),
                StoredJsonContext.Default.DictionaryStringDictionaryStringString);
            if (raw is null)
                return new Dictionary<string, IReadOnlyDictionary<string, string>>();

            var catalog = new Dictionary<string, IReadOnlyDictionary<string, string>>(raw.Count);
            foreach (var language in raw)
            {
                if (string.IsNullOrEmpty(language.Key) || language.Value is null)
                    continue;

                catalog[language.Key] = language.Value;
            }

            return catalog;
        }
        catch (JsonException)
        {
            return new Dictionary<string, IReadOnlyDictionary<string, string>>();
        }
    }
}
