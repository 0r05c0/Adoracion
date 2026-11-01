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
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Localization;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Status text for the splash card. It does not start the app.
/// </summary>
public partial class SplashViewModel : ObservableObject
{
    private readonly Translations _translations;

    /// <summary>
    /// Creates the splash with <paramref name="translations"/> for the status line.
    /// </summary>
    /// <param name="translations">The language catalog.</param>
    public SplashViewModel(Translations translations)
    {
        _translations = translations ?? throw new ArgumentNullException(nameof(translations));
        SetStatus("Splash_InitUI");
    }

    /// <summary>
    /// Gets the line under the title.
    /// </summary>
    [ObservableProperty]
    private string _statusText = string.Empty;

    /// <summary>
    /// Gets or sets whether the progress bar is moving. It starts moving.
    /// </summary>
    [ObservableProperty]
    private bool _isBusy = true;

    /// <summary>
    /// Shows the translation for <paramref name="key"/>. A missing key shows its default text.
    /// </summary>
    /// <param name="key">A splash status key, such as Splash_InitUI.</param>
    public void SetStatus(string key)
    {
        StatusText = _translations.GetString(key, Fallback(key));
    }

    private static string Fallback(string key) => key switch
    {
        "Splash_InitUI" => "Initializing interface...",
        "Splash_Hymns" => "Loading hymn files...",
        "Splash_Visualizer" => "Preparing visualizer...",
        _ => key
    };
}
