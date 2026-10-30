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

using Adoracion.Core.Media;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// Checks the in-memory playlist store.
/// </summary>
public class FakePlaylistStoreTests
{
    /// <summary>
    /// Save keeps order, replace keeps the name, and delete removes the playlist.
    /// </summary>
    [Fact]
    public void Save_list_order_delete_and_exists()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday",
        [
            new MediaFile { Name = "a.mp3", FilePath = @"C:\a.mp3" },
            new MediaFile { Name = "b.mp3", FilePath = @"C:\b.mp3" }
        ]);
        store.Save("Monday", [new MediaFile { Name = "c.mp3" }]);

        Assert.Equal(new[] { "Monday", "Sunday" }, store.ListNames());
        Assert.Equal(new[] { "a.mp3", "b.mp3" }, store.Load("Sunday").Select(item => item.Name ?? string.Empty).ToArray());
        Assert.True(store.Exists("Sunday"));

        store.Save("Sunday", [new MediaFile { Name = "only.mp3" }]);
        Assert.Equal(new[] { "only.mp3" }, store.Load("Sunday").Select(item => item.Name ?? string.Empty).ToArray());

        store.Delete("Sunday");
        Assert.False(store.Exists("Sunday"));
        Assert.Empty(store.Load("Sunday"));
    }
}
