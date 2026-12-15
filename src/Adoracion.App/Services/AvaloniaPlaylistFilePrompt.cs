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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;

namespace Adoracion.App.Services;

/// <summary>
/// Shows <see cref="PlaylistFileWindow"/> on the operator window. A missing owner is a dismiss.
/// </summary>
public sealed class AvaloniaPlaylistFilePrompt : IPlaylistFilePrompt
{
    /// <inheritdoc />
    public async Task<bool> ShowAsync(PlaylistFileViewModel files)
    {
        var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null)
            return false;

        var dialog = new PlaylistFileWindow { DataContext = files };
        try
        {
            return await dialog.ShowDialog<bool>(owner);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
