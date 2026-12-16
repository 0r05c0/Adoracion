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

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Adoracion.App.ViewModels;
using Adoracion.Core.Drives;
using Adoracion.Core.Media;

namespace Adoracion.App.Views;

/// <summary>
/// Library tabs, search, the hymns folder button, and the right-click menus. The USB tab lists sticks when more than one is connected.
/// </summary>
public partial class LibraryView : UserControl
{
    private const string HymnsMenuTag = "hymns";

    private readonly HashSet<ListBoxItem> _tabClicks = [];

    /// <summary>
    /// Creates the library view.
    /// </summary>
    public LibraryView()
    {
        InitializeComponent();

        // Load does not assign the x:Name fields, so the lists are found by name.
        var tabs = this.FindControl<ListBox>("FavoritesTab");
        var rows = this.FindControl<ListBox>("LibraryRows");
        if (tabs is not null)
            tabs.ContainerPrepared += OnTabPrepared;
        if (rows is not null)
            rows.ContainerPrepared += OnRowPrepared;
    }

    // The hymns tab opens its folder. A USB tab with more than one stick offers those volumes. Other tabs have no tab menu.
    private void OnTabPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (sender is not ListBox tabs || e.Container is not ListBoxItem item)
            return;

        WatchTabClick(item);
        if (ItemAt(tabs, e.Index) is not LibraryTab tab)
        {
            item.ContextMenu = null;
            return;
        }

        if (tab.IsHymns)
        {
            if (item.ContextMenu?.Tag as string != HymnsMenuTag)
            {
                var menu = CreateOpenMenu(nameof(LibraryViewModel.OpenHymnsFolderCommand));
                menu.Tag = HymnsMenuTag;
                item.ContextMenu = menu;
            }

            return;
        }

        item.ContextMenu = tab.HasDrivePicker ? CreateDriveMenu(tab) : null;
    }

    // A later left click on the USB tab that is already selected opens the drive list. The first click still selects the tab.
    private void WatchTabClick(ListBoxItem item)
    {
        if (_tabClicks.Add(item))
            item.AddHandler(InputElement.PointerPressedEvent, OnTabPointerPressed, RoutingStrategies.Tunnel);
    }

    private void OnTabPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not ListBoxItem item || !e.GetCurrentPoint(item).Properties.IsLeftButtonPressed)
            return;

        if (item.DataContext is not LibraryTab { HasDrivePicker: true } tab)
            return;

        if (DataContext is not LibraryViewModel library || !ReferenceEquals(library.SelectedTab, tab))
            return;

        item.ContextMenu?.Open(item);
        e.Handled = true;
    }

    private void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (sender is not ListBox rows || e.Container is not ListBoxItem item)
            return;

        item.Classes.Set("sidebar", true);
        item.ContextMenu ??= CreateOpenMenu(nameof(LibraryViewModel.RevealItemCommand));
        if (item.ContextMenu.Items[0] is MenuItem entry)
            entry.CommandParameter = ItemAt(rows, e.Index) is MediaFile file ? file.FilePath : null;
    }

    private static object? ItemAt(ListBox list, int index) =>
        index >= 0 && index < list.Items.Count ? list.Items[index] : null;

    private ContextMenu CreateOpenMenu(string commandName)
    {
        var entry = new MenuItem();
        entry.Bind(MenuItem.HeaderProperty, MenuBinding(nameof(LibraryViewModel.OpenInExplorerLabel)));
        entry.Bind(MenuItem.CommandProperty, MenuBinding(commandName));
        var icon = new PathIcon();
        icon.Bind(PathIcon.DataProperty, this.GetResourceObservable("FolderOpenIcon"));
        entry.Icon = icon;

        var menu = new ContextMenu();
        menu.Items.Add(entry);
        return menu;
    }

    private ContextMenu CreateDriveMenu(LibraryTab tab)
    {
        var menu = new ContextMenu();
        foreach (var volume in tab.DriveChoices)
        {
            var entry = new MenuItem
            {
                Header = DriveCaption(volume),
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = volume.Id == tab.SelectedDriveId,
                CommandParameter = volume.Id
            };
            entry.Bind(MenuItem.CommandProperty, MenuBinding(nameof(LibraryViewModel.SelectDriveCommand)));
            menu.Items.Add(entry);
        }

        return menu;
    }

    private static string DriveCaption(DriveVolume volume) =>
        string.IsNullOrWhiteSpace(volume.Name) ? volume.Root : volume.Name;

    private Binding MenuBinding(string member) =>
        new("DataContext." + member) { Source = this };

    /// <summary>
    /// Gets whether the library search box has the keyboard.
    /// </summary>
    public bool SearchHasFocus => SearchBox()?.IsFocused == true;

    /// <summary>
    /// Moves the keyboard to the library search box.
    /// </summary>
    public void FocusSearch() => SearchBox()?.Focus();

    /// <summary>
    /// Moves the keyboard off the library search box.
    /// </summary>
    public void ClearSearchFocus()
    {
        if (!SearchHasFocus)
            return;

        // A focus change during the key event is undone when that event ends.
        Dispatcher.UIThread.Post(MoveFocusOffSearch, DispatcherPriority.Background);
    }

    // The hymn list is hidden while the library is empty, so Escape uses whichever of the two is on screen.
    private void MoveFocusOffSearch()
    {
        if (!SearchHasFocus)
            return;

        if (TakeFocus(this.FindControl<ListBox>("LibraryRows")))
            return;

        TakeFocus(this.FindControl<StackPanel>("LibraryEmpty"));
    }

    private static bool TakeFocus(InputElement? target)
    {
        if (target is not { IsEffectivelyEnabled: true, IsEffectivelyVisible: true })
            return false;

        // A list keeps Focusable false and sends the keyboard to its rows. An empty list has no row to take it.
        target.Focusable = true;
        return target.Focus();
    }

    private TextBox? SearchBox() => this.FindControl<TextBox>("LibrarySearch");

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
