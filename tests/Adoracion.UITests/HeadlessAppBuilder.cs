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
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Adoracion.App.Converters;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(Adoracion.UITests.HeadlessAppBuilder))]

namespace Adoracion.UITests;

/// <summary>
/// Headless application used only so view tests can build a window.
/// </summary>
public class HeadlessApp : Application
{
    /// <summary>
    /// Applies a theme so controls can be created without a desktop session.
    /// </summary>
    public override void Initialize()
    {
        Resources["IconKeyConverter"] = new IconKeyConverter();
        Resources["EqualTextConverter"] = new EqualTextConverter();
        Resources["HexBrushConverter"] = new HexBrushConverter();
        Styles.Add(new FluentTheme());
        var baseUri = new Uri("avares://Adoracion.App/");
        Resources.MergedDictionaries.Add(new ResourceInclude(baseUri)
        {
            Source = new Uri("avares://Adoracion.App/Themes/Icons.axaml")
        });
        Styles.Add(new StyleInclude(baseUri)
        {
            Source = new Uri("avares://Adoracion.App/Themes/DarkTheme.axaml")
        });
    }
}

/// <summary>
/// Builds the headless Avalonia application for UI tests.
/// </summary>
public class HeadlessAppBuilder
{
    /// <summary>
    /// Starts Avalonia with Skia so a headless test can read bitmap pixels, and with no desktop windowing backend.
    /// </summary>
    /// <returns>The application builder used by the headless test runner.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false
            });
}
