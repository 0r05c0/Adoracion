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

using Adoracion.Core.Displays;

namespace Adoracion.Core.Tests;

/// <summary>
/// Screen selection without a real monitor.
/// </summary>
public class DisplayPlacementTests
{
    /// <summary>
    /// One screen is shared. Two screens use the saved id, or the non-primary screen when that id is missing.
    /// </summary>
    [Fact]
    public void Selection_covers_one_screen_two_screens_and_a_missing_saved_id()
    {
        var only = Screen("primary", primary: true, x: 0);
        var alone = DisplayPlacement.Select(new[] { only }, "missing");
        Assert.Equal("primary", alone.AudienceId);
        Assert.Equal("primary", alone.OperatorId);
        Assert.True(only.IsPrimary);

        var primary = Screen("primary", primary: true, x: 0);
        var projector = Screen("projector", primary: false, x: 1920);
        var saved = DisplayPlacement.Select(new[] { primary, projector }, "projector");
        Assert.Equal("projector", saved.AudienceId);
        Assert.Equal("primary", saved.OperatorId);

        var missing = DisplayPlacement.Select(new[] { primary, projector }, "gone");
        Assert.Equal("projector", missing.AudienceId);
        Assert.Equal("primary", missing.OperatorId);
    }

    /// <summary>
    /// A display change re-runs selection. The operator target is the other screen, or the only screen.
    /// </summary>
    [Fact]
    public void A_display_change_reselects_and_the_operator_lands_opposite_the_audience()
    {
        var layout = new FakeLayout(Screen("primary", primary: true, x: 0));
        var selection = new DisplaySelection(layout, () => "gone");
        Assert.True(layout.DetailRequests > 0);
        Assert.Equal("primary", selection.Current.AudienceId);
        Assert.Equal("primary", DisplayPlacement.Opposite(layout.Screens, selection.Current.AudienceId!));

        layout.Items.Add(Screen("projector", primary: false, x: 1920));
        layout.Raise();

        Assert.Equal("projector", selection.Current.AudienceId);
        Assert.Equal("primary", selection.Current.OperatorId);
        Assert.Equal("primary", DisplayPlacement.Opposite(layout.Screens, "projector"));
    }

    /// <summary>
    /// Maximize fills the work area, leaving the taskbar gap outside the rectangle.
    /// </summary>
    [Fact]
    public void Maximize_uses_the_work_area()
    {
        var screen = new DisplayScreen(
            "primary",
            x: 0,
            y: 0,
            width: 1920,
            height: 1080,
            workX: 0,
            workY: 0,
            workWidth: 1920,
            workHeight: 1040,
            isPrimary: true,
            scale: 1);

        var rect = DisplayPlacement.Maximize(screen);

        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), rect);
        Assert.NotEqual(screen.Height, rect.Height);
    }

    /// <summary>
    /// The audience window fills the audience screen when there are two screens, and stays put on one screen.
    /// </summary>
    [Fact]
    public void The_audience_window_fills_the_second_screen_only()
    {
        var primary = Screen("primary", primary: true, x: 0);
        var projector = Screen("projector", primary: false, x: 1920);
        var screens = new[] { primary, projector };

        var two = DisplayPlacement.Audience(screens, DisplayPlacement.Select(screens, null));
        Assert.Equal(new ScreenRect(1920, 0, 1920, 1080), two);

        var one = new[] { primary };
        Assert.Null(DisplayPlacement.Audience(one, DisplayPlacement.Select(one, null)));
        Assert.Null(DisplayPlacement.Audience(Array.Empty<DisplayScreen>(), new DisplayChoice(null, null)));
    }

    private static DisplayScreen Screen(string id, bool primary, int x) =>
        new(id, x, 0, 1920, 1080, x, 0, 1920, 1040, primary, 1);

    private sealed class FakeLayout : IDisplayLayout
    {
        public FakeLayout(params DisplayScreen[] screens)
        {
            Items = screens.ToList();
        }

        public List<DisplayScreen> Items { get; }

        public IReadOnlyList<DisplayScreen> Screens => Items;

        public event EventHandler? Changed;

        public int DetailRequests { get; private set; }

        public void RequestScreenDetails() => DetailRequests++;

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
