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
/// Language, logging, crossfade, and the media engine.
/// </summary>
public partial class GeneralSettingsView : UserControl
{
    /// <summary>
    /// Creates the general settings page.
    /// </summary>
    public GeneralSettingsView()
    {
        InitializeComponent();
        if (EngineList is not null)
            EngineList.ContainerPrepared += OnEnginePrepared;
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private static void OnEnginePrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is Control item && sender is ComboBox list && e.Index >= 0 && e.Index < list.ItemCount && list.Items[e.Index] is ViewModels.EngineOption option)
            item.IsEnabled = option.Enabled;
    }
}
