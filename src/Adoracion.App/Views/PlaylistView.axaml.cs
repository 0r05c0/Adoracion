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
/// The playlist list. A drop calls <see cref="ViewModels.PlaylistViewModel.Drop"/>.
/// </summary>
public partial class PlaylistView : UserControl
{
    /// <summary>
    /// Creates the playlist view.
    /// </summary>
    public PlaylistView()
    {
        InitializeComponent();
        if (PlaylistItems is not null)
            PlaylistItems.ContainerPrepared += OnRowPrepared;
    }

    private static void OnRowPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not ListBoxItem item || sender is not ListBox list)
            return;

        var row = e.Index >= 0 && e.Index < list.ItemCount ? list.Items[e.Index] : null;
        item.Classes.Set("playlist", true);
        if (row is PlaylistItem playlistRow)
        {
            item.Classes.Set("current", playlistRow.IsCurrent);
            item.Classes.Set("selected", playlistRow.IsSelected);
        }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
