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
/// Accepts toolbar updates and never reports a click. Linux and macOS register this service.
/// </summary>
public sealed class NullThumbnailToolbarService : IThumbnailToolbarService
{
    /// <inheritdoc />
    public void SetButtons(IReadOnlyList<ThumbnailButton> buttons)
    {
    }

    /// <inheritdoc />
    public void ClearButtons()
    {
    }

    /// <inheritdoc />
    public event EventHandler<ThumbnailButtonId>? ButtonClicked
    {
        add { }
        remove { }
    }
}
