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

namespace Adoracion.App.Views;

/// <summary>
/// The updates page: a check, and on Windows an install.
/// </summary>
public partial class UpdatesSettingsView : UserControl
{
    /// <summary>
    /// Creates the updates page.
    /// </summary>
    public UpdatesSettingsView()
    {
        InitializeComponent();
    }
}
