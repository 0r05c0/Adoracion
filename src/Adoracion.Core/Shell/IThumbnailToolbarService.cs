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

namespace Adoracion.Core.Shell;

/// <summary>
/// Shows transport buttons on the window thumbnail. The Windows adapter talks to the shell.
/// Linux and macOS use a service that does nothing.
/// </summary>
public interface IThumbnailToolbarService
{
    /// <summary>
    /// Shows <paramref name="buttons"/> on the thumbnail. A later call with the same count updates them.
    /// </summary>
    /// <param name="buttons">The buttons, in the order the operator should see.</param>
    void SetButtons(IReadOnlyList<ThumbnailButton> buttons);

    /// <summary>
    /// Hides the buttons. The shell has no remove, so a bound window updates them to hidden.
    /// </summary>
    void ClearButtons();

    /// <summary>
    /// Occurs when the operator clicks a button. The argument is that button's id.
    /// </summary>
    event EventHandler<ThumbnailButtonId>? ButtonClicked;
}
