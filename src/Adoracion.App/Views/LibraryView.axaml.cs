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
using Avalonia.Markup.Xaml;

namespace Adoracion.App.Views;

/// <summary>
/// Library tabs, search, and the hymns folder button.
/// </summary>
public partial class LibraryView : UserControl
{
    /// <summary>
    /// Creates the library view.
    /// </summary>
    public LibraryView()
    {
        InitializeComponent();
        if (LibraryRows is not null)
            LibraryRows.ContainerPrepared += OnRowPrepared;
    }

    private static void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem item)
            item.Classes.Set("sidebar", true);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
