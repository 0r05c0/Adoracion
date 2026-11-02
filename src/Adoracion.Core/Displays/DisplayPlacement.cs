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

using System.Collections.Generic;
using System.Linq;

namespace Adoracion.Core.Displays;

/// <summary>
/// Which screen shows the audience and which screen shows the operator.
/// </summary>
/// <param name="AudienceId">The audience screen, or null when there is no display.</param>
/// <param name="OperatorId">The operator screen, or null when there is no display.</param>
public readonly record struct DisplayChoice(string? AudienceId, string? OperatorId);

/// <summary>
/// Chooses the audience screen and the work-area rectangle for maximize.
/// </summary>
public static class DisplayPlacement
{
    /// <summary>
    /// Selects the audience and operator screens.
    /// </summary>
    /// <param name="screens">The current displays.</param>
    /// <param name="savedId">The saved audience screen id. A missing id is ignored.</param>
    /// <returns>The choice. One screen is shared. Two screens put the audience on the saved id, or on the non-primary screen.</returns>
    public static DisplayChoice Select(IReadOnlyList<DisplayScreen> screens, string? savedId)
    {
        if (screens.Count == 0)
            return new DisplayChoice(null, null);

        if (screens.Count == 1)
            return new DisplayChoice(screens[0].Id, screens[0].Id);

        var audience = screens.FirstOrDefault(screen => screen.Id == savedId);
        audience ??= screens.FirstOrDefault(screen => !screen.IsPrimary) ?? screens[0];
        var op = screens.First(screen => screen.Id != audience.Id);
        return new DisplayChoice(audience.Id, op.Id);
    }

    /// <summary>
    /// Returns the screen opposite the audience screen. One screen returns that screen.
    /// </summary>
    /// <param name="screens">The current displays.</param>
    /// <param name="audienceId">The audience screen id.</param>
    /// <returns>The operator target.</returns>
    public static string Opposite(IReadOnlyList<DisplayScreen> screens, string audienceId)
    {
        if (screens.Count <= 1)
            return screens.Count == 0 ? string.Empty : screens[0].Id;

        return screens.First(screen => screen.Id != audienceId).Id;
    }

    /// <summary>
    /// Returns the full bounds of the audience screen when it is not the operator screen.
    /// </summary>
    /// <param name="screens">The current displays.</param>
    /// <param name="choice">The audience and operator screens.</param>
    /// <returns>The audience bounds, or null when one screen is shared and the audience window must not cover the operator.</returns>
    public static ScreenRect? Audience(IReadOnlyList<DisplayScreen> screens, DisplayChoice choice)
    {
        if (choice.AudienceId is null || choice.AudienceId == choice.OperatorId)
            return null;

        var screen = screens.FirstOrDefault(candidate => candidate.Id == choice.AudienceId);
        return screen is null ? null : new ScreenRect(screen.X, screen.Y, screen.Width, screen.Height);
    }

    /// <summary>
    /// Returns the work area of <paramref name="screen"/>. Maximize fills that rectangle, not the full bounds.
    /// </summary>
    /// <param name="screen">The screen the operator window is on.</param>
    /// <returns>The work area.</returns>
    public static ScreenRect Maximize(DisplayScreen screen) =>
        new(screen.WorkX, screen.WorkY, screen.WorkWidth, screen.WorkHeight);
}
