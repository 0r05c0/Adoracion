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
/// Applies a theme choice to the running app. Story 31 calls this port.
/// </summary>
public interface IThemeApplier
{
    /// <summary>
    /// Applies <paramref name="choice"/>. A failure leaves the base theme in place.
    /// </summary>
    /// <param name="choice">The built-in mode or a user theme file.</param>
    /// <returns>Whether it applied, and the error text when it did not.</returns>
    ThemeApplyResult Apply(ThemeChoice choice);
}

/// <summary>
/// The outcome of applying a theme.
/// </summary>
/// <param name="Applied">True when the choice is now showing.</param>
/// <param name="Error">The parser or load message when <paramref name="Applied"/> is false.</param>
public sealed record ThemeApplyResult(bool Applied, string? Error);
