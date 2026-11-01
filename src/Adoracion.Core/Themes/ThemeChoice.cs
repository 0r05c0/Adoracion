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
/// The theme to apply. A null file means the built-in theme for the mode.
/// </summary>
/// <param name="Mode">Dark or light.</param>
/// <param name="CustomFile">The user theme file, or null for the built-in theme.</param>
public sealed record ThemeChoice(ThemeMode Mode, string? CustomFile);
