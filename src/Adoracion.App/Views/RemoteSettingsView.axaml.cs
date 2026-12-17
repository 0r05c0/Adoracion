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
/// The Remote Control page: the switch, the port, and the QR codes.
/// </summary>
public partial class RemoteSettingsView : UserControl
{
    /// <summary>
    /// Creates the Remote Control page.
    /// </summary>
    public RemoteSettingsView()
    {
        InitializeComponent();
    }
}
