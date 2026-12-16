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
/// The wallpaper settings page. It shows the background image from the text draft.
/// </summary>
/// <param name="Settings">The audience text and background draft.</param>
public sealed record WallpaperSettingsPage(TextWallpaperViewModel Settings);
