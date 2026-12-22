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
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Controls;

/// <summary>
/// The mini player card. MiniPlayerTheme decides the layout. A missing part is ignored.
/// </summary>
public class MiniPlayer : TemplatedControl
{
    /// <summary>The playlist rows.</summary>
    public static readonly StyledProperty<IEnumerable?> ItemsProperty =
        AvaloniaProperty.Register<MiniPlayer, IEnumerable?>(nameof(Items));

    /// <summary>The row the list has selected.</summary>
    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<MiniPlayer, object?>(nameof(SelectedItem));

    /// <summary>The large title under the list.</summary>
    public static readonly StyledProperty<string?> NowPlayingTitleProperty =
        AvaloniaProperty.Register<MiniPlayer, string?>(nameof(NowPlayingTitle));

    /// <summary>The track count in the header.</summary>
    public static readonly StyledProperty<string?> CountTextProperty =
        AvaloniaProperty.Register<MiniPlayer, string?>(nameof(CountText));

    /// <summary>The empty-list message.</summary>
    public static readonly StyledProperty<string?> EmptyTextProperty =
        AvaloniaProperty.Register<MiniPlayer, string?>(nameof(EmptyText));

    /// <summary>Whether shuffle is on.</summary>
    public static readonly StyledProperty<bool> IsShuffleOnProperty =
        AvaloniaProperty.Register<MiniPlayer, bool>(nameof(IsShuffleOn));

    /// <summary>Plays the previous row.</summary>
    public static readonly StyledProperty<ICommand?> PreviousCommandProperty =
        AvaloniaProperty.Register<MiniPlayer, ICommand?>(nameof(PreviousCommand));

    /// <summary>Plays the next row.</summary>
    public static readonly StyledProperty<ICommand?> NextCommandProperty =
        AvaloniaProperty.Register<MiniPlayer, ICommand?>(nameof(NextCommand));

    /// <summary>True when the list has no rows.</summary>
    public static readonly DirectProperty<MiniPlayer, bool> IsEmptyProperty =
        AvaloniaProperty.RegisterDirect<MiniPlayer, bool>(nameof(IsEmpty), player => player.IsEmpty);

    /// <summary>True when the card uses the blurred glass background.</summary>
    public static readonly StyledProperty<bool> UsesGlassProperty =
        AvaloniaProperty.Register<MiniPlayer, bool>(nameof(UsesGlass));

    private readonly System.Collections.Generic.List<INotifyPropertyChanged> _watched = new();
    private Control? _drag;
    private Border? _chrome;
    private ListBox? _rows;
    private INotifyCollectionChanged? _changes;
    private bool _isEmpty = true;
    private bool _syncingSelection;

    /// <summary>Occurs when the operator double-clicks a row.</summary>
    public event Action<PlaylistItem>? RowPlayed;

    /// <summary>Gets or sets the playlist rows.</summary>
    public IEnumerable? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    /// <summary>Gets or sets the selected row.</summary>
    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>Gets or sets the large title.</summary>
    public string? NowPlayingTitle
    {
        get => GetValue(NowPlayingTitleProperty);
        set => SetValue(NowPlayingTitleProperty, value);
    }

    /// <summary>Gets or sets the track count.</summary>
    public string? CountText
    {
        get => GetValue(CountTextProperty);
        set => SetValue(CountTextProperty, value);
    }

    /// <summary>Gets or sets the empty-list message.</summary>
    public string? EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    /// <summary>Gets or sets whether shuffle is on.</summary>
    public bool IsShuffleOn
    {
        get => GetValue(IsShuffleOnProperty);
        set => SetValue(IsShuffleOnProperty, value);
    }

    /// <summary>Gets or sets the previous command.</summary>
    public ICommand? PreviousCommand
    {
        get => GetValue(PreviousCommandProperty);
        set => SetValue(PreviousCommandProperty, value);
    }

    /// <summary>Gets or sets the next command.</summary>
    public ICommand? NextCommand
    {
        get => GetValue(NextCommandProperty);
        set => SetValue(NextCommandProperty, value);
    }

    /// <summary>Gets whether the list has no rows.</summary>
    public bool IsEmpty
    {
        get => _isEmpty;
        private set => SetAndRaise(IsEmptyProperty, ref _isEmpty, value);
    }

    /// <summary>Gets or sets whether the card uses the blurred glass background.</summary>
    public bool UsesGlass
    {
        get => GetValue(UsesGlassProperty);
        set => SetValue(UsesGlassProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_drag is not null)
            _drag.PointerPressed -= OnDragPressed;

        _drag = e.NameScope.Find<Control>("PART_DragArea");
        if (_drag is not null)
            _drag.PointerPressed += OnDragPressed;

        if (_chrome is not null)
        {
            _chrome.SizeChanged -= OnChromeSizeChanged;
            _chrome.PropertyChanged -= OnChromePropertyChanged;
        }

        _chrome = e.NameScope.Find<Border>("PART_Chrome");
        if (_chrome is not null)
        {
            _chrome.SizeChanged += OnChromeSizeChanged;
            _chrome.PropertyChanged += OnChromePropertyChanged;
            ClipChrome();
        }

        if (_rows is not null)
        {
            _rows.SelectionChanged -= OnRowSelected;
            _rows.DoubleTapped -= OnRowDoubleTapped;
            _rows.ContainerPrepared -= OnRowPrepared;
        }

        _rows = e.NameScope.Find<ListBox>("PART_Rows");
        if (_rows is null)
            return;

        _rows.SelectionChanged += OnRowSelected;
        _rows.DoubleTapped += OnRowDoubleTapped;
        _rows.ContainerPrepared += OnRowPrepared;
        ShowSelection();
        RevealCurrent();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsProperty)
            WatchItems();
        else if (change.Property == SelectedItemProperty)
            ShowSelection();
        else if (change.Property == UsesGlassProperty)
            Classes.Set("glass", UsesGlass);
    }

    private void OnChromeSizeChanged(object? sender, SizeChangedEventArgs e) => ClipChrome();

    private void OnChromePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Border.CornerRadiusProperty)
            ClipChrome();
    }

    /// <summary>
    /// Cuts the card, including the preview, to the chrome corner radius. A border radius alone leaves the preview square.
    /// </summary>
    private void ClipChrome()
    {
        if (_chrome is null || _chrome.Bounds.Width <= 0 || _chrome.Bounds.Height <= 0)
            return;

        var radius = _chrome.CornerRadius;
        var rect = new Rect(_chrome.Bounds.Size);
        _chrome.Clip = radius.IsUniform
            ? new RectangleGeometry(rect, radius.TopLeft, radius.TopLeft)
            : RoundedRect(rect, radius);
    }

    private static Geometry RoundedRect(Rect rect, CornerRadius radius)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(rect.X + radius.TopLeft, rect.Y), true);
        context.LineTo(new Point(rect.Right - radius.TopRight, rect.Y));
        context.ArcTo(new Point(rect.Right, rect.Y + radius.TopRight), new Size(radius.TopRight, radius.TopRight), 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(rect.Right, rect.Bottom - radius.BottomRight));
        context.ArcTo(new Point(rect.Right - radius.BottomRight, rect.Bottom), new Size(radius.BottomRight, radius.BottomRight), 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(rect.X + radius.BottomLeft, rect.Bottom));
        context.ArcTo(new Point(rect.X, rect.Bottom - radius.BottomLeft), new Size(radius.BottomLeft, radius.BottomLeft), 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(rect.X, rect.Y + radius.TopLeft));
        context.ArcTo(new Point(rect.X + radius.TopLeft, rect.Y), new Size(radius.TopLeft, radius.TopLeft), 0, false, SweepDirection.Clockwise);
        context.EndFigure(true);
        return geometry;
    }

    private void WatchItems()
    {
        if (_changes is not null)
            _changes.CollectionChanged -= OnItemsChanged;

        UnwatchRows();
        _changes = Items as INotifyCollectionChanged;
        if (_changes is not null)
            _changes.CollectionChanged += OnItemsChanged;

        WatchRows();
        IsEmpty = CountItems() == 0;
        RevealCurrent();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchRows();
        IsEmpty = CountItems() == 0;
        RevealCurrent();
    }

    private void WatchRows()
    {
        UnwatchRows();
        if (Items is null)
            return;

        foreach (var item in Items)
        {
            if (item is not INotifyPropertyChanged notify)
                continue;

            notify.PropertyChanged += OnRowPropertyChanged;
            _watched.Add(notify);
        }
    }

    private void UnwatchRows()
    {
        foreach (var notify in _watched)
            notify.PropertyChanged -= OnRowPropertyChanged;

        _watched.Clear();
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlaylistItem.ShowsBars) || sender is not PlaylistItem item)
            return;

        if (_rows?.ContainerFromItem(item) is ListBoxItem container)
            container.Classes.Set("current", item.ShowsBars);

        if (item.ShowsBars)
            RevealCurrent();
    }

    private int CountItems()
    {
        if (Items is null)
            return 0;

        var count = 0;
        foreach (var _ in Items)
            count++;

        return count;
    }

    private void ShowSelection()
    {
        if (_rows is null || _syncingSelection || ReferenceEquals(_rows.SelectedItem, SelectedItem))
            return;

        _syncingSelection = true;
        _rows.SelectedItem = SelectedItem;
        _syncingSelection = false;
    }

    private void OnRowSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_rows is null || _syncingSelection || ReferenceEquals(SelectedItem, _rows.SelectedItem))
            return;

        _syncingSelection = true;
        SelectedItem = _rows.SelectedItem;
        _syncingSelection = false;
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual visual)
            return;

        var container = visual as ListBoxItem ?? visual.FindAncestorOfType<ListBoxItem>();
        if (container?.DataContext is PlaylistItem item)
            RowPlayed?.Invoke(item);
    }

    private void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not ListBoxItem item)
            return;

        item.Classes.Set("mini-row", true);
        item.Classes.Set("current", item.DataContext is PlaylistItem row && row.ShowsBars);
    }

    private void RevealCurrent()
    {
        if (_rows is null || Items is null)
            return;

        foreach (var item in Items)
        {
            if (item is PlaylistItem row && row.ShowsBars)
            {
                _rows.ScrollIntoView(row);
                return;
            }
        }
    }

    private void OnDragPressed(object? sender, PointerPressedEventArgs e)
    {
        var window = TopLevel.GetTopLevel(this) as Window;
        if (window is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        window.BeginMoveDrag(e);
    }
}
