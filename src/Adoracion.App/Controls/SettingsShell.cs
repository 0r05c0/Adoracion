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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Adoracion.App.Controls;

/// <summary>
/// The settings window frame. SettingsShellTheme places the sidebar and the page.
/// A mouse wheel moves to the next or previous page, unless the pointer is over a slider
/// or a page scroller that can still move.
/// </summary>
public class SettingsShell : TemplatedControl
{
    private ListBox? _nav;

    /// <summary>
    /// Creates the shell and listens for the mouse wheel before a child scroller sees it.
    /// </summary>
    public SettingsShell()
    {
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_nav is not null)
            _nav.ContainerPrepared -= OnNavPrepared;

        _nav = e.NameScope.Find<ListBox>("PART_Sidebar");
        if (_nav is not null)
            _nav.ContainerPrepared += OnNavPrepared;
    }

    private static void OnNavPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem item)
            item.Classes.Set("settings-nav", true);
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Math.Abs(e.Delta.Y) < 0.5 || LeaveWheelToChild(e) || _nav is null || _nav.ItemCount == 0)
            return;

        // A positive Y is a wheel turn toward the top of the page list.
        var next = _nav.SelectedIndex + (e.Delta.Y > 0 ? -1 : 1);
        if (next < 0 || next >= _nav.ItemCount)
        {
            e.Handled = true;
            return;
        }

        _nav.SelectedIndex = next;
        _nav.ScrollIntoView(_nav.SelectedItem!);
        e.Handled = true;
    }

    private bool LeaveWheelToChild(PointerWheelEventArgs e)
    {
        if (e.Source is not Visual visual)
            return false;

        for (Visual? node = visual; node is not null && node != this; node = node.GetVisualParent())
        {
            if (node is Slider)
                return true;

            if (node is ScrollViewer viewer && CanScroll(viewer, e.Delta.Y) && !Inside(viewer, _nav))
                return true;
        }

        return false;
    }

    private static bool CanScroll(ScrollViewer viewer, double deltaY)
    {
        var max = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        if (deltaY > 0)
            return viewer.Offset.Y > 0.5;

        return viewer.Offset.Y < max - 0.5;
    }

    private static bool Inside(Visual node, Visual? ancestor)
    {
        if (ancestor is null)
            return false;

        for (Visual? current = node; current is not null; current = current.GetVisualParent())
        {
            if (current == ancestor)
                return true;
        }

        return false;
    }
}
