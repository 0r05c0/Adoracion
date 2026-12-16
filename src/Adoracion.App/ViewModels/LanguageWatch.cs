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
using Adoracion.Core.Localization;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Listens for a language change and drops that listen when released.
/// </summary>
internal sealed class LanguageWatch : IDisposable
{
    private readonly Translations? _translations;
    private EventHandler? _onChanged;

    /// <summary>
    /// Starts listening. A missing catalog does nothing.
    /// </summary>
    /// <param name="translations">The active catalog. Null skips the listen.</param>
    /// <param name="refresh">Runs after the language changes.</param>
    public LanguageWatch(Translations? translations, Action refresh)
    {
        if (translations is null)
            return;

        ArgumentNullException.ThrowIfNull(refresh);
        _translations = translations;
        _onChanged = (_, _) => refresh();
        translations.LanguageChanged += _onChanged;
    }

    /// <summary>
    /// Stops listening. A second call does nothing.
    /// </summary>
    public void Dispose()
    {
        if (_translations is not null && _onChanged is not null)
            _translations.LanguageChanged -= _onChanged;

        _onChanged = null;
    }
}
