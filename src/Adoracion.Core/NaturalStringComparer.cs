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

namespace Adoracion.Core;

/// <summary>
/// Compares hymn names so digit runs sort by value and letters ignore case.
/// </summary>
public sealed class NaturalStringComparer : IComparer<string>
{
    /// <summary>
    /// Compares two names. A longer run of leading zeros sorts first when the numbers are equal.
    /// </summary>
    /// <param name="x">The first name.</param>
    /// <param name="y">The second name.</param>
    /// <returns>A negative value when <paramref name="x"/> comes first.</returns>
    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
            return 0;
        if (x is null)
            return -1;
        if (y is null)
            return 1;

        var ix = 0;
        var iy = 0;
        while (ix < x.Length && iy < y.Length)
        {
            if (char.IsDigit(x[ix]) && char.IsDigit(y[iy]))
            {
                var compared = CompareNumber(x, y, ref ix, ref iy);
                if (compared != 0)
                    return compared;

                continue;
            }

            var letter = char.ToUpperInvariant(x[ix]).CompareTo(char.ToUpperInvariant(y[iy]));
            if (letter != 0)
                return letter;

            ix++;
            iy++;
        }

        return (x.Length - ix).CompareTo(y.Length - iy);
    }

    private static int CompareNumber(string x, string y, ref int ix, ref int iy)
    {
        var xZeros = CountZeros(x, ref ix);
        var yZeros = CountZeros(y, ref iy);
        var xStart = ix;
        var yStart = iy;
        while (ix < x.Length && char.IsDigit(x[ix]))
            ix++;
        while (iy < y.Length && char.IsDigit(y[iy]))
            iy++;

        var xLength = ix - xStart;
        var yLength = iy - yStart;
        if (xLength != yLength)
            return xLength.CompareTo(yLength);

        for (var i = 0; i < xLength; i++)
        {
            var digit = x[xStart + i].CompareTo(y[yStart + i]);
            if (digit != 0)
                return digit;
        }

        if (xZeros != yZeros)
            return yZeros.CompareTo(xZeros);

        return 0;
    }

    private static int CountZeros(string text, ref int index)
    {
        var zeros = 0;
        while (index < text.Length && text[index] == '0')
        {
            zeros++;
            index++;
        }

        return zeros;
    }
}
