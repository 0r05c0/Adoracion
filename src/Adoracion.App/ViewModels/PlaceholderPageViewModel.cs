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

namespace Adoracion.App.ViewModels;

/// <summary>
/// The page shown until a later story fills the settings section.
/// </summary>
public sealed class PlaceholderPageViewModel
{
    /// <summary>
    /// Creates the placeholder.
    /// </summary>
    /// <param name="title">The page title.</param>
    /// <param name="description">The note under the title.</param>
    public PlaceholderPageViewModel(string title, string description)
    {
        Title = title;
        Description = description;
    }

    /// <summary>Gets the page title.</summary>
    public string Title { get; }

    /// <summary>Gets the note under the title.</summary>
    public string Description { get; }
}
