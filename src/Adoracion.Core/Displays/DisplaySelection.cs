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

namespace Adoracion.Core.Displays;

/// <summary>
/// Re-runs screen selection when the layout changes. It requests screen details before reading names.
/// </summary>
public sealed class DisplaySelection
{
    private readonly IDisplayLayout _layout;
    private readonly Func<string?> _savedId;

    /// <summary>
    /// Creates the selection and reads the layout once.
    /// </summary>
    /// <param name="layout">The display port.</param>
    /// <param name="savedId">Returns the saved audience screen id.</param>
    public DisplaySelection(IDisplayLayout layout, Func<string?> savedId)
    {
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _savedId = savedId ?? throw new ArgumentNullException(nameof(savedId));
        _layout.Changed += (_, _) => Reselect();
        Reselect();
    }

    /// <summary>
    /// Gets the choice from the last selection.
    /// </summary>
    public DisplayChoice Current { get; private set; }

    /// <summary>
    /// Reads the layout again.
    /// </summary>
    public void Reselect()
    {
        _layout.RequestScreenDetails();
        Current = DisplayPlacement.Select(_layout.Screens, _savedId());
    }
}
