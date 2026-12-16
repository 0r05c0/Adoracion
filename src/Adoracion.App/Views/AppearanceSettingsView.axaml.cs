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
using System.ComponentModel;
using Avalonia.Controls;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// Theme mode cards and the custom-theme dropdown.
/// </summary>
public partial class AppearanceSettingsView : UserControl
{
    private AppearanceSettingsViewModel? _page;

    /// <summary>
    /// Creates the appearance page.
    /// </summary>
    public AppearanceSettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
    }

    private void Hook()
    {
        if (_page is not null)
            _page.PropertyChanged -= OnPageChanged;

        _page = DataContext as AppearanceSettingsViewModel;
        if (_page is not null)
            _page.PropertyChanged += OnPageChanged;

        Mark();
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppearanceSettingsViewModel.LightSelected)
            or nameof(AppearanceSettingsViewModel.DarkSelected)
            or null)
            Mark();
    }

    private void Mark()
    {
        if (LightCard is null || DarkCard is null)
            return;

        LightCard.Classes.Set("selected", _page?.LightSelected == true);
        DarkCard.Classes.Set("selected", _page?.DarkSelected == true);
    }

    private void OnThemeSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_page is null || e.AddedItems.Count == 0 || e.AddedItems[0] is not ThemeOption option)
            return;
        if (string.Equals(_page.SelectedTheme?.Name, option.Name, StringComparison.OrdinalIgnoreCase))
            return;

        _page.SelectedTheme = option;
    }
}
