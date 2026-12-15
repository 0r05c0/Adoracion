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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// The playlist list. A double-click starts that row. Dragging a row calls <see cref="ViewModels.PlaylistViewModel.Drop"/>.
/// </summary>
public partial class PlaylistView : UserControl
{
    private const double DragThreshold = 4;
    private Grid? _header;
    private ListBox? _rows;
    private int _dragFrom = -1;
    private int _dropIndex = -1;
    private int _clickCount;
    private double _gap;
    private Point _dragStart;
    private bool _dragMoved;

    /// <summary>
    /// Creates the playlist view.
    /// </summary>
    public PlaylistView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            WireRows();
            _header = this.FindControl<Grid>("PlaylistHeaderGrid");
            if (_header is not null)
                _header.SizeChanged += (_, _) => SyncColumnWidth();
        };
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        WireRows();
        SyncColumnWidth();
        return size;
    }

    private void SyncColumnWidth()
    {
        _header ??= this.FindControl<Grid>("PlaylistHeaderGrid");
        if (_header is null || _rows is null || _rows.Bounds.Width <= 0)
            return;

        var width = _rows.Bounds.Width;
        _header.Width = width;
        _rows.MinWidth = width;
        foreach (var container in _rows.GetRealizedContainers())
        {
            if (container is ListBoxItem item)
                ApplyRowWidth(item, width);
        }
    }

    private static void ApplyRowWidth(ListBoxItem item, double width)
    {
        var border = item.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(row => row.Classes.Contains("playlist-row"));
        if (border?.Child is Grid grid)
            grid.Width = width;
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
        list.AddHandler(PointerCaptureLostEvent, OnCaptureLost, routes, handledEventsToo: true);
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
        _clickCount = e.ClickCount;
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
        RememberGap();
        ShowDrop(IndexAt(point));
        e.Handled = true;
    }

    private void OnRowReleased(object? sender, PointerReleasedEventArgs e)
    {
        var from = _dragFrom;
        var moved = _dragMoved;
        var clicks = _clickCount;
        var rows = _rows;
        _dragFrom = -1;
        _dragMoved = false;
        _clickCount = 0;
        var to = moved && rows is not null ? IndexAt(e.GetPosition(rows)) : -1;
        ClearDrop();
        if (rows is not null && ReferenceEquals(e.Pointer.Captured, rows))
            e.Pointer.Capture(null);

        if (from < 0 || e.InitialPressMouseButton != MouseButton.Left || DataContext is not PlaylistViewModel playlist)
            return;

        // Movement past the drag threshold is a reorder. A double-click plays only when the pointer stayed put.
        if (moved)
        {
            if (to < 0 || to == from)
                return;

            playlist.Drop(from, to);
            e.Handled = true;
            return;
        }

        if (clicks >= 2 && from < playlist.Items.Count)
            _ = playlist.PlayRowAsync(playlist.Items[from]);
    }

    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_dragFrom < 0)
            return;

        _dragFrom = -1;
        _dragMoved = false;
        _clickCount = 0;
        ClearDrop();
    }

    private void RememberGap()
    {
        if (_gap > 0 || _rows?.ContainerFromIndex(_dragFrom) is not ListBoxItem source)
            return;

        if (source.Bounds.Height > 0)
            _gap = source.Bounds.Height;
    }

    private void ShowDrop(int to)
    {
        _dropIndex = to;
        var openedGap = false;
        if (_rows is not null)
        {
            for (var index = 0; index < _rows.ItemCount; index++)
            {
                if (_rows.ContainerFromIndex(index) is not ListBoxItem row)
                    continue;

                PaintRow(row, index);
                if (row.Margin != default)
                    openedGap = true;
            }
        }

        if (openedGap || to < 0 || to == _dragFrom)
            HideLine();
        else
            ShowLine(to);
    }

    private void PaintRow(ListBoxItem row, int index)
    {
        var dragging = _dragMoved && index == _dragFrom;
        row.Classes.Set("dragging", dragging);
        row.Opacity = dragging ? 0.4 : 1;
        var margin = DropMargin(index);
        if (row.Margin != margin)
            row.Margin = margin;
    }

    private Thickness DropMargin(int index)
    {
        if (!_dragMoved || _gap <= 0 || index != _dropIndex || index == _dragFrom)
            return default;

        return _dragFrom < index ? new Thickness(0, 0, 0, _gap) : new Thickness(0, _gap, 0, 0);
    }

    private void ShowLine(int to)
    {
        var line = this.FindControl<Border>("DropLine");
        if (line?.Parent is not Visual parent || _rows is null)
            return;

        double y = 0;
        var placed = false;
        for (var index = 0; index < _rows.ItemCount; index++)
        {
            if (_rows.ContainerFromIndex(index) is not ListBoxItem row)
                continue;

            var origin = row.TranslatePoint(default, _rows);
            if (origin is null)
                continue;

            if (index >= to)
            {
                y = origin.Value.Y - row.Margin.Top;
                placed = true;
                break;
            }

            y = origin.Value.Y + row.Bounds.Height + row.Margin.Bottom;
            placed = true;
        }

        if (!placed)
            return;

        var onParent = _rows.TranslatePoint(new Point(0, y), parent);
        if (onParent is null)
            return;

        line.Margin = new Thickness(8, Math.Max(0, onParent.Value.Y - 1), 8, 0);
        line.IsVisible = true;
    }

    private void HideLine()
    {
        if (this.FindControl<Border>("DropLine") is { } line)
            line.IsVisible = false;
    }

    private void ClearDrop()
    {
        _dropIndex = -1;
        _gap = 0;
        if (_rows is not null)
        {
            for (var index = 0; index < _rows.ItemCount; index++)
            {
                if (_rows.ContainerFromIndex(index) is ListBoxItem row)
                    PaintRow(row, index);
            }
        }

        HideLine();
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

            var top = origin.Value.Y - row.Margin.Top;
            var bottom = origin.Value.Y + row.Bounds.Height + row.Margin.Bottom;
            if (point.X >= origin.Value.X && point.X < origin.Value.X + row.Bounds.Width && point.Y >= top && point.Y < bottom)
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

    private void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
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

        if (_header is not null && _header.Bounds.Width > 0)
            ApplyRowWidth(item, _header.Bounds.Width);

        PaintRow(item, e.Index);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
