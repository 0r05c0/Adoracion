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
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Adoracion.App.Views;

/// <summary>
/// The settings window. One instance stays open until the operator closes it.
/// </summary>
public partial class SettingsWindow : Window
{
    /// <summary>
    /// Creates the settings window.
    /// </summary>
    public SettingsWindow()
    {
        InitializeComponent();
        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }

    /// <summary>
    /// Gets how many times the operator window asked this window to come forward.
    /// Headless does not set <see cref="WindowBase.IsActive"/>, so the count is the signal.
    /// </summary>
    public int ActivationRequests { get; private set; }

    /// <summary>
    /// Brings the open settings window forward.
    /// </summary>
    public new void Activate()
    {
        ActivationRequests++;
        base.Activate();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
