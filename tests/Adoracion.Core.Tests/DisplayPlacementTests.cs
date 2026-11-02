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
    /// The picker shows the screen id and whether it is the primary display.
    /// </summary>
    [Fact]
    public void A_screen_is_listed_by_id_and_role()
    {
        var primary = new DisplayScreen("DISPLAY1", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1);
        var other = new DisplayScreen("DISPLAY2", 1920, 0, 1920, 1080, 1920, 0, 1920, 1080, false, 1);

        Assert.Equal("DISPLAY1 (Primary)", primary.ToString());
        Assert.Equal("DISPLAY2 (Secondary)", other.ToString());
    }

    /// <summary>
    /// A restored window is centered in the work area and never larger than it.
    /// </summary>
    [Fact]
    public void Centered_places_the_window_in_the_middle_and_fits_small_areas()
    {
        var area = new ScreenRect(100, 50, 1920, 1040);

        Assert.Equal(new ScreenRect(510, 210, 1100, 720), DisplayPlacement.Centered(area, 1100, 720));
        Assert.Equal(new ScreenRect(100, 50, 800, 600), DisplayPlacement.Centered(new ScreenRect(100, 50, 800, 600), 1100, 720));
    }

    /// <summary>
    /// The audience window fills the second screen. The operator fills the primary work area.
    /// </summary>
    [Fact]
    public void The_audience_fills_the_second_screen_and_the_operator_the_primary_work_area()
    {
        var screens = new[] { Screen("primary", primary: true, x: 0), Screen("projector", primary: false, x: 1920) };

        var plan = DisplayPlacement.Plan(screens, null);

        Assert.Equal(new ScreenRect(1920, 0, 1920, 1080), plan.Audience);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), plan.Operator);
    }

    /// <summary>
    /// A projector to the left of the primary screen has negative coordinates and still gets the audience.
    /// </summary>
    [Fact]
    public void A_screen_left_of_the_primary_keeps_its_negative_origin()
    {
        var screens = new[] { Screen("projector", primary: false, x: -1920), Screen("primary", primary: true, x: 0) };

        var plan = DisplayPlacement.Plan(screens, null);

        Assert.Equal(new ScreenRect(-1920, 0, 1920, 1080), plan.Audience);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), plan.Operator);
    }

    /// <summary>
    /// With three screens the saved id wins, a missing id falls back to the first non-primary screen, and the operator never shares it.
    /// </summary>
    [Fact]
    public void Three_screens_use_the_saved_id_or_the_first_non_primary()
    {
        var screens = new[]
        {
            Screen("primary", primary: true, x: 0),
            Screen("left", primary: false, x: 1920),
            Screen("right", primary: false, x: 3840)
        };

        Assert.Equal(new ScreenRect(3840, 0, 1920, 1080), DisplayPlacement.Plan(screens, "right").Audience);
        Assert.Equal(new ScreenRect(1920, 0, 1920, 1080), DisplayPlacement.Plan(screens, "gone").Audience);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), DisplayPlacement.Plan(screens, "right").Operator);
    }

    /// <summary>
    /// One screen is shared, so the audience has no bounds of its own. No screens plan nothing.
    /// </summary>
    [Fact]
    public void One_screen_is_shared_and_no_screen_plans_nothing()
    {
        var one = DisplayPlacement.Plan(new[] { Screen("primary", primary: true, x: 0) }, null);
        Assert.Null(one.Audience);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), one.Operator);

        var none = DisplayPlacement.Plan(Array.Empty<DisplayScreen>(), null);
        Assert.Null(none.Audience);
        Assert.Null(none.Operator);
    }

    /// <summary>
    /// Two screens with the same name still get different roles, and unique ids keep them apart.
    /// </summary>
    [Fact]
    public void Screens_with_the_same_name_get_different_roles()
    {
        var same = new[] { Screen("Generic Monitor", primary: true, x: 0), Screen("Generic Monitor", primary: false, x: 1920) };

        var plan = DisplayPlacement.Plan(same, null);
        Assert.Equal(new ScreenRect(1920, 0, 1920, 1080), plan.Audience);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), plan.Operator);

        var ids = ScreenIds.Unique(new[] { "Generic Monitor", "Generic Monitor", "HDMI-1" });
        Assert.Equal(new[] { "Generic Monitor-0", "Generic Monitor-1", "HDMI-1" }, ids);
        var choice = DisplayPlacement.Select(
            new[] { Screen(ids[0], primary: true, x: 0), Screen(ids[1], primary: false, x: 1920) },
            null);
        Assert.NotEqual(choice.AudienceId, choice.OperatorId);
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
