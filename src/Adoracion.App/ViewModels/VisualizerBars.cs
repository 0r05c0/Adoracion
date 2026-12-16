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

namespace Adoracion.App.ViewModels;

/// <summary>
/// Maps playback levels onto the operator card.
/// A level of 0 stays at <see cref="Rest"/>, the short bar v1 used when the visualizer was reset.
/// </summary>
public static class VisualizerBars
{
    /// <summary>Gets how many bars the transport card draws.</summary>
    public const int CardCount = 15;

    /// <summary>Gets the short bar, as a fraction of the theme height. v1 resets each bar to 5/35.</summary>
    public const double Rest = 5d / 35d;

    /// <summary>
    /// Builds <paramref name="count"/> marks parked at <see cref="Rest"/>.
    /// </summary>
    /// <param name="count">How many bars to return.</param>
    /// <returns>One mark per bar.</returns>
    public static LevelMark[] Marks(int count)
    {
        var marks = new LevelMark[count];
        for (var index = 0; index < count; index++)
            marks[index] = new LevelMark(Rest);

        return marks;
    }

    /// <summary>
    /// Builds <paramref name="count"/> bar scales from <paramref name="levels"/>. Empty and silent levels stay at <see cref="Rest"/>.
    /// </summary>
    /// <param name="levels">Levels from 0 to 1 published by the playback port.</param>
    /// <param name="count">How many bars to return.</param>
    /// <returns>One scale per bar, from <see cref="Rest"/> to 1.</returns>
    public static double[] Scale(IReadOnlyList<double>? levels, int count)
    {
        var bars = new double[count];
        for (var index = 0; index < count; index++)
        {
            var level = Sample(levels, index, count);
            if (level < 0)
                level = 0;
            else if (level > 1)
                level = 1;

            bars[index] = Rest + level * (1 - Rest);
        }

        return bars;
    }

    private static double Sample(IReadOnlyList<double>? levels, int index, int count)
    {
        if (levels is null || levels.Count == 0 || count < 1)
            return 0;

        if (levels.Count == count)
            return levels[index];

        var start = index * levels.Count / count;
        var end = (index + 1) * levels.Count / count;
        if (end <= start)
            end = Math.Min(levels.Count, start + 1);

        var peak = 0d;
        for (var cursor = start; cursor < end; cursor++)
        {
            if (levels[cursor] > peak)
                peak = levels[cursor];
        }

        return peak;
    }
}
