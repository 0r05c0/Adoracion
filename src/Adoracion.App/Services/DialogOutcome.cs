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

namespace Adoracion.App.Services;

/// <summary>
/// How the operator left a dialog. Closing the window is a dismiss.
/// </summary>
public enum DialogOutcome
{
    /// <summary>The window was closed without a button.</summary>
    Dismiss = 0,

    /// <summary>The operator accepted.</summary>
    Accept,

    /// <summary>The operator cancelled.</summary>
    Cancel
}
