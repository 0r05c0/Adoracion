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

namespace Adoracion.Core.Displays;

/// <summary>
/// The displays the operator can target. The Avalonia adapter is the production implementation.
/// </summary>
public interface IDisplayLayout
{
    /// <summary>
    /// Gets the current screens.
    /// </summary>
    IReadOnlyList<DisplayScreen> Screens { get; }

    /// <summary>
    /// Occurs when the display configuration changes.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Asks the platform for screen names before the caller trusts them.
    /// </summary>
    void RequestScreenDetails();
}
