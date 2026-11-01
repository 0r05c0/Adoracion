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
/// One row in the settings sidebar. The icon key is a string so this type stays free of Avalonia.
/// </summary>
/// <param name="Id">The page id.</param>
/// <param name="TitleKey">The language-file key for the title.</param>
/// <param name="IconKey">The icon resource key.</param>
/// <param name="Title">The title in the active language.</param>
public sealed record SettingsPage(string Id, string TitleKey, string IconKey, string Title);
