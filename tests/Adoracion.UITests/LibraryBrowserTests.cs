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
using Avalonia.Headless.XUnit;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// The library region exposes search, favorites, and the hymns folder button.
/// </summary>
public class LibraryBrowserTests
{
    /// <summary>
    /// The search box, the favorites tab, and the open-folder button are in the shell.
    /// </summary>
    [AvaloniaFact]
    public void Search_favorites_and_open_folder_exist()
    {
        var window = new MainWindow();
        window.Show();

        var library = window.FindControl<LibraryView>("Library");
        Assert.NotNull(library);
        Assert.NotNull(library.FindControl<TextBox>("LibrarySearch"));
        Assert.NotNull(library.FindControl<Control>("FavoritesTab"));
        Assert.NotNull(library.FindControl<Button>("OpenHymnsFolderButton"));
        window.Close();
    }
}
