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

using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;

namespace Adoracion.App.Views;

/// <summary>
/// Library tabs, search, the hymns folder button, and the right-click menus.
/// </summary>
public partial class LibraryView : UserControl
{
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

    // The hymns tab opens its folder. Favorites, a folder tab, and USB do not get that menu.
    private void OnTabPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (sender is not ListBox tabs || e.Container is not ListBoxItem item)
            return;

        if (ItemAt(tabs, e.Index) is LibraryTab { IsHymns: true })
            item.ContextMenu ??= CreateOpenMenu(nameof(LibraryViewModel.OpenHymnsFolderCommand));
        else
            item.ContextMenu = null;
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

    private Binding MenuBinding(string member) =>
        new("DataContext." + member) { Source = this };

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
