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
using System.Linq;

namespace Adoracion.Core.Displays;

/// <summary>
/// Which screen shows the audience and which screen shows the operator.
/// </summary>
/// <param name="AudienceId">The audience screen, or null when there is no display.</param>
/// <param name="OperatorId">The operator screen, or null when there is no display.</param>
public readonly record struct DisplayChoice(string? AudienceId, string? OperatorId);

/// <summary>
/// Where each window goes.
/// </summary>
/// <param name="Operator">The work area the operator window fills, or null with no display.</param>
/// <param name="Audience">The bounds the audience window fills, or null when it shares the operator screen.</param>
public readonly record struct DisplayPlan(ScreenRect? Operator, ScreenRect? Audience);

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

        var (audienceIndex, operatorIndex) = Roles(screens, savedId);
        return new DisplayChoice(screens[audienceIndex].Id, screens[operatorIndex].Id);
    }

    /// <summary>
    /// Plans both windows: the operator work area and the audience bounds.
    /// </summary>
    /// <param name="screens">The current displays.</param>
    /// <param name="savedId">The saved audience screen id.</param>
    /// <returns>The plan. The audience is null with one screen or none, so the audience window must not cover the operator.</returns>
    public static DisplayPlan Plan(IReadOnlyList<DisplayScreen> screens, string? savedId)
    {
        if (screens.Count == 0)
            return new DisplayPlan(null, null);

        if (screens.Count == 1)
            return new DisplayPlan(Maximize(screens[0]), null);

        var (audienceIndex, operatorIndex) = Roles(screens, savedId);
        var audience = screens[audienceIndex];
        return new DisplayPlan(
            Maximize(screens[operatorIndex]),
            new ScreenRect(audience.X, audience.Y, audience.Width, audience.Height));
    }

    // Two screens that report the same name still get different roles, because the roles are indexes.
    private static (int Audience, int Operator) Roles(IReadOnlyList<DisplayScreen> screens, string? savedId)
    {
        var audienceIndex = IndexOf(screens, screen => screen.Id == savedId);
        if (audienceIndex < 0)
            audienceIndex = IndexOf(screens, screen => !screen.IsPrimary);
        if (audienceIndex < 0)
            audienceIndex = 0;

        var operatorIndex = IndexOf(screens, (_, index) => index != audienceIndex);
        return (audienceIndex, operatorIndex);
    }

    private static int IndexOf(IReadOnlyList<DisplayScreen> screens, Func<DisplayScreen, bool> match) =>
        IndexOf(screens, (screen, _) => match(screen));

    private static int IndexOf(IReadOnlyList<DisplayScreen> screens, Func<DisplayScreen, int, bool> match)
    {
        for (var index = 0; index < screens.Count; index++)
        {
            if (match(screens[index], index))
                return index;
        }

        return -1;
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
    /// Returns the work area of <paramref name="screen"/>. Maximize fills that rectangle, not the full bounds.
    /// </summary>
    /// <param name="screen">The screen the operator window is on.</param>
    /// <returns>The work area.</returns>
    public static ScreenRect Maximize(DisplayScreen screen) =>
        new(screen.WorkX, screen.WorkY, screen.WorkWidth, screen.WorkHeight);

    /// <summary>
    /// Returns a window of the wanted size centered in <paramref name="area"/>. A window larger than the area is shrunk to it.
    /// </summary>
    /// <param name="area">The work area, in pixels.</param>
    /// <param name="width">The wanted width, in pixels.</param>
    /// <param name="height">The wanted height, in pixels.</param>
    /// <returns>The restored rectangle.</returns>
    public static ScreenRect Centered(ScreenRect area, int width, int height)
    {
        var fitted = new ScreenRect(0, 0, Math.Min(width, area.Width), Math.Min(height, area.Height));
        return new ScreenRect(
            area.X + (area.Width - fitted.Width) / 2,
            area.Y + (area.Height - fitted.Height) / 2,
            fitted.Width,
            fitted.Height);
    }
}
