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
/// Logging, crossfade, the forward skip on next, the media engine, and the operator shortcuts.
/// </summary>
public partial class PlaybackSettingsView : UserControl
{
    /// <summary>
    /// Creates the playback page.
    /// </summary>
    public PlaybackSettingsView()
    {
        InitializeComponent();
        // Load does not assign the x:Name field, so the list is found by name.
        if (this.FindControl<ComboBox>("EngineList") is { } list)
            list.ContainerPrepared += OnEnginePrepared;
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private static void OnEnginePrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not Control item)
            return;

        // DataContext is the row this container is showing. The index is only a fallback.
        var option = item.DataContext as ViewModels.EngineOption;
        if (option is null && sender is ComboBox list && e.Index >= 0 && e.Index < list.ItemCount)
            option = list.Items[e.Index] as ViewModels.EngineOption;

        if (option is not null)
            item.IsEnabled = option.Enabled;
    }

    private void OnEngineSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not ViewModels.GeneralSettingsViewModel page || e.AddedItems.Count == 0 || e.AddedItems[0] is not ViewModels.EngineOption option)
            return;

        page.SelectedEngine = option;
    }
}
