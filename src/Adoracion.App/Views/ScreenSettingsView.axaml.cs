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
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// The audience screen dropdown. A choice is stored when it changes.
/// </summary>
public partial class ScreenSettingsView : UserControl
{
    /// <summary>
    /// Creates the screen page.
    /// </summary>
    public ScreenSettingsView()
    {
        InitializeComponent();
    }

    private void OnScreenSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not ScreenSettingsViewModel page || e.AddedItems.Count == 0 || e.AddedItems[0] is not ScreenOption option)
            return;

        page.Selected = option;
    }
}
