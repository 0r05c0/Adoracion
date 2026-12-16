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
using Adoracion.Core.Settings;

namespace Adoracion.Core.Localization;

/// <summary>
/// Looks up interface text for the saved language and tells listeners when it changes.
/// </summary>
public sealed class Translations
{
    /// <summary>
    /// Gets the language used when none has been saved.
    /// </summary>
    public const string DefaultLanguage = "en";

    private readonly ISettingsStore _settings;
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _catalog;
    private string _language;

    /// <summary>
    /// Loads the language saved in <paramref name="settings"/> when that catalog contains it.
    /// </summary>
    /// <param name="settings">The store that keeps the language code.</param>
    /// <param name="catalog">Translations keyed by language code, then by string key.</param>
    public Translations(
        ISettingsStore settings,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalog)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        var saved = _settings.GetSetting(SettingKeys.Language, DefaultLanguage);
        _language = _catalog.ContainsKey(saved) || _catalog.Count == 0 ? saved : DefaultLanguage;
        if (_language.Length == 0)
            _language = DefaultLanguage;
    }

    /// <summary>
    /// Occurs after <see cref="SetLanguage"/> changes the language.
    /// </summary>
    public event EventHandler? LanguageChanged;

    /// <summary>
    /// Gets the active language code.
    /// </summary>
    public string Language => _language;

    /// <summary>
    /// Gets the language codes in the catalog.
    /// </summary>
    public IReadOnlyCollection<string> Languages => _catalog.Keys.ToArray();

    /// <summary>
    /// Returns the name shown for <paramref name="languageCode"/>. A missing name uses the code in uppercase.
    /// </summary>
    /// <param name="languageCode">A catalog language code.</param>
    /// <returns>The <c>__displayName</c> entry, or the code in uppercase.</returns>
    public string NameOf(string languageCode)
    {
        if (!string.IsNullOrEmpty(languageCode)
            && _catalog.TryGetValue(languageCode, out var table)
            && table.TryGetValue("__displayName", out var name)
            && !string.IsNullOrWhiteSpace(name))
            return name;

        return (languageCode ?? string.Empty).ToUpperInvariant();
    }

    /// <summary>
    /// Returns the translation for <paramref name="key"/>, or <paramref name="fallback"/> when it is missing.
    /// </summary>
    /// <param name="key">The translation key.</param>
    /// <param name="fallback">The text used when the catalog has no entry.</param>
    /// <returns>The translation or the fallback. This method does not throw for a missing key.</returns>
    public string GetString(string key, string fallback)
    {
        if (string.IsNullOrEmpty(key))
            return fallback;

        if (_catalog.TryGetValue(_language, out var table) && table.TryGetValue(key, out var translation))
            return translation;

        return fallback;
    }

    /// <summary>
    /// Saves <paramref name="languageCode"/> and notifies listeners.
    /// </summary>
    /// <param name="languageCode">The language to show. A code missing from a non-empty catalog is ignored.</param>
    public void SetLanguage(string languageCode)
    {
        if (string.IsNullOrEmpty(languageCode))
            return;
        if (_catalog.Count > 0 && !_catalog.ContainsKey(languageCode))
            return;
        if (_language == languageCode)
            return;

        _language = languageCode;
        _settings.SetSetting(SettingKeys.Language, languageCode);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}
