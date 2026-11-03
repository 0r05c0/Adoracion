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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// The playlist list. Dragging a row calls <see cref="ViewModels.PlaylistViewModel.Drop"/>.
/// </summary>
public partial class PlaylistView : UserControl
{
    private const double DragThreshold = 4;
    private ListBox? _rows;
    private int _dragFrom = -1;
    private Point _dragStart;
    private bool _dragMoved;

    /// <summary>
    /// Creates the playlist view.
    /// </summary>
    public PlaylistView()
    {
        InitializeComponent();
        Loaded += (_, _) => WireRows();
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        WireRows();
        return size;
    }

    private void WireRows()
    {
        if (_rows is not null)
            return;

        var list = this.FindControl<ListBox>("PlaylistItems");
        if (list is null)
            return;

        _rows = list;
        list.ContainerPrepared += OnRowPrepared;
        var routes = RoutingStrategies.Direct | RoutingStrategies.Bubble;
        list.AddHandler(PointerPressedEvent, OnRowPressed, routes, handledEventsToo: true);
        list.AddHandler(PointerMovedEvent, OnRowMoved, routes, handledEventsToo: true);
        list.AddHandler(PointerReleasedEvent, OnRowReleased, routes, handledEventsToo: true);
    }

    private void OnRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_rows is null || IsOnButton(e.Source))
            return;

        var point = e.GetPosition(_rows);
        if (!e.GetCurrentPoint(_rows).Properties.IsLeftButtonPressed)
            return;

        var index = IndexAt(point);
        if (index < 0)
            return;

        _dragFrom = index;
        _dragStart = point;
        _dragMoved = false;
        e.Pointer.Capture(_rows);
    }

    private void OnRowMoved(object? sender, PointerEventArgs e)
    {
        if (_dragFrom < 0 || _rows is null)
            return;

        if (!e.GetCurrentPoint(_rows).Properties.IsLeftButtonPressed)
            return;

        var point = e.GetPosition(_rows);
        if (Math.Abs(point.X - _dragStart.X) < DragThreshold && Math.Abs(point.Y - _dragStart.Y) < DragThreshold)
            return;

        _dragMoved = true;
        e.Handled = true;
    }

    private void OnRowReleased(object? sender, PointerReleasedEventArgs e)
    {
        var from = _dragFrom;
        var moved = _dragMoved;
        _dragFrom = -1;
        _dragMoved = false;
        if (_rows is not null && ReferenceEquals(e.Pointer.Captured, _rows))
            e.Pointer.Capture(null);

        if (!moved || from < 0 || _rows is null || e.InitialPressMouseButton != MouseButton.Left)
            return;

        var to = IndexAt(e.GetPosition(_rows));
        if (to < 0 || to == from || DataContext is not PlaylistViewModel playlist)
            return;

        playlist.Drop(from, to);
        e.Handled = true;
    }

    private int IndexAt(Point point)
    {
        if (_rows is null)
            return -1;

        for (var index = 0; index < _rows.ItemCount; index++)
        {
            if (_rows.ContainerFromIndex(index) is not ListBoxItem row)
                continue;

            var origin = row.TranslatePoint(default, _rows);
            if (origin is null)
                continue;

            if (new Rect(origin.Value, row.Bounds.Size).Contains(point))
                return index;
        }

        return -1;
    }

    private static bool IsOnButton(object? source)
    {
        var visual = source as Visual;
        while (visual is not null)
        {
            if (visual is Button)
                return true;

            visual = visual.GetVisualParent();
        }

        return false;
    }

    private static void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not ListBoxItem item || sender is not ListBox list)
            return;

        var row = e.Index >= 0 && e.Index < list.ItemCount ? list.Items[e.Index] : null;
        item.Classes.Set("playlist", true);
        if (row is PlaylistItem playlistRow)
        {
            item.Classes.Set("current", playlistRow.IsCurrent);
            item.Classes.Set("selected", playlistRow.IsSelected);
        }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
