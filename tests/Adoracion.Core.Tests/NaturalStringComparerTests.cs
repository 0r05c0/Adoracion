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

using Adoracion.Core;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks natural order for hymn names.
/// </summary>
public class NaturalStringComparerTests
{
    private readonly NaturalStringComparer _comparer = new();

    /// <summary>
    /// Digit runs sort by value, so track 2 comes before track 10.
    /// </summary>
    [Fact]
    public void Digits_sort_before_a_longer_number()
    {
        Assert.True(_comparer.Compare("track2", "track10") < 0);
        Assert.True(_comparer.Compare("2", "10") < 0);
        Assert.True(_comparer.Compare("alpha", "beta") < 0);
        Assert.True(_comparer.Compare("2", "a") < 0);
    }

    /// <summary>
    /// The same number with more leading zeros sorts first.
    /// </summary>
    [Fact]
    public void Leading_zeros_sort_before_the_same_number()
    {
        Assert.True(_comparer.Compare("item02", "item2") < 0);
        Assert.True(_comparer.Compare("item2", "item10") < 0);
    }

    /// <summary>
    /// Letter case does not change the order.
    /// </summary>
    [Fact]
    public void Mixed_case_uses_the_same_order()
    {
        Assert.True(_comparer.Compare("Track2", "track10") < 0);
        Assert.Equal(0, _comparer.Compare("Hymn", "hymn"));
    }
}
