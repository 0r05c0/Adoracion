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
using System.ComponentModel;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One row in the settings sidebar. The icon key is a string so this type stays free of Avalonia.
/// </summary>
public sealed class SettingsPage : INotifyPropertyChanged
{
    private readonly string _titleFallback;
    private string _title;

    /// <summary>
    /// Creates a sidebar row.
    /// </summary>
    /// <param name="id">The page id.</param>
    /// <param name="titleKey">The language-file key for the title.</param>
    /// <param name="iconKey">The icon resource key.</param>
    /// <param name="title">The title in the active language.</param>
    /// <param name="titleFallback">The English title used when the key is missing.</param>
    public SettingsPage(string id, string titleKey, string iconKey, string title, string titleFallback)
    {
        Id = id;
        TitleKey = titleKey;
        IconKey = iconKey;
        _title = title;
        _titleFallback = titleFallback;
    }

    /// <summary>Gets the page id.</summary>
    public string Id { get; }

    /// <summary>Gets the language-file key for the title.</summary>
    public string TitleKey { get; }

    /// <summary>Gets the icon resource key.</summary>
    public string IconKey { get; }

    /// <summary>Gets the title in the active language.</summary>
    public string Title => _title;

    /// <summary>
    /// Occurs when <see cref="Title"/> changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Replaces the title from the active language.
    /// </summary>
    /// <param name="translate">Looks up a key, using the fallback when the catalog has no entry.</param>
    internal void Retitle(Func<string, string, string> translate)
    {
        var next = translate(TitleKey, _titleFallback);
        if (_title == next)
            return;

        _title = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
    }
}
