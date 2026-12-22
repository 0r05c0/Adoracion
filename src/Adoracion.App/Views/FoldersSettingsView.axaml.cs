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
using Avalonia.Input;
using Avalonia.Interactivity;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// The hymns folder and the extra media folders.
/// </summary>
public partial class FoldersSettingsView : UserControl
{
    /// <summary>
    /// Creates the folders page.
    /// </summary>
    public FoldersSettingsView()
    {
        InitializeComponent();
    }

    // A prefix such as /tmp is already a folder, so the path is saved only after the edit ends.
    private void OnHymnsPathLostFocus(object? sender, RoutedEventArgs e) => ApplyHymnsPath();

    private void OnHymnsPathKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        ApplyHymnsPath();
        e.Handled = true;
    }

    private void ApplyHymnsPath()
    {
        if (DataContext is FoldersSettingsViewModel page)
            page.ApplyHymnsCommand.Execute(null);
    }
}
