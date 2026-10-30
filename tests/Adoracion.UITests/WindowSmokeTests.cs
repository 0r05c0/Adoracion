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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace Adoracion.UITests;

/// <summary>
/// Proves the headless harness can construct a window.
/// </summary>
public class WindowSmokeTests
{
    /// <summary>
    /// The application builder is running and a window can be shown without a desktop session.
    /// </summary>
    [AvaloniaFact]
    public void Application_builder_starts_and_a_window_can_be_created()
    {
        Assert.NotNull(Application.Current);

        var window = new Window
        {
            Title = "Smoke",
            Width = 320,
            Height = 200
        };

        window.Show();

        Assert.True(window.IsVisible);
        window.Close();
    }
}
