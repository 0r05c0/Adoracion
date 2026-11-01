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

namespace Adoracion.Core.Themes;

/// <summary>
/// The name, author, and mode read from a theme file, plus the path of that file.
/// </summary>
/// <param name="Name">The theme name.</param>
/// <param name="Author">The author, or Unknown when the file omits it.</param>
/// <param name="Mode">The mode this file implements.</param>
/// <param name="FilePath">The theme file.</param>
public sealed record ThemeManifest(string Name, string Author, ThemeMode Mode, string FilePath);
