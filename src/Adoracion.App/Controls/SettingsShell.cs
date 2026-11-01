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
using Avalonia.Controls.Primitives;

namespace Adoracion.App.Controls;

/// <summary>
/// The settings window frame. SettingsShellTheme places the sidebar and the page.
/// </summary>
public class SettingsShell : TemplatedControl
{
    private ListBox? _nav;

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_nav is not null)
            _nav.ContainerPrepared -= OnNavPrepared;

        _nav = e.NameScope.Find<ListBox>("PART_Sidebar");
        if (_nav is not null)
            _nav.ContainerPrepared += OnNavPrepared;
    }

    private static void OnNavPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem item)
            item.Classes.Set("settings-nav", true);
    }
}
