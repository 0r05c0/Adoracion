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

using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Checks the in-memory favorite list.
/// </summary>
public class FakeFavoriteStoreTests
{
    /// <summary>
    /// Add, duplicate add, remove, and an empty path leave a single meaningful row.
    /// </summary>
    [Fact]
    public void Add_remove_duplicate_and_empty_path()
    {
        var store = new FakeFavoriteStore();

        store.Add("");
        store.Add(@"C:\Track.mp3");
        store.Add(@"c:\track.mp3");

        Assert.Single(store.GetAll());
        Assert.True(store.Contains(@"C:\TRACK.mp3"));

        store.Remove(@"c:\track.mp3");
        Assert.Empty(store.GetAll());
        Assert.False(store.Contains(""));
    }
}
