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
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// The language page. A choice is stored when the dropdown changes.
/// </summary>
public partial class GeneralSettingsView : UserControl
{
    /// <summary>
    /// Creates the language page.
    /// </summary>
    public GeneralSettingsView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnLanguageSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not GeneralSettingsViewModel page || e.AddedItems.Count == 0 || e.AddedItems[0] is not LanguageOption option)
            return;

        page.SelectedLanguage = option;
    }
}
