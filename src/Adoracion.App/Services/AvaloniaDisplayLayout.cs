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
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Adoracion.Core.Displays;

namespace Adoracion.App.Services;

/// <summary>
/// Reads Avalonia <see cref="Screens"/>. It does not use WinForms or a window handle.
/// </summary>
public sealed class AvaloniaDisplayLayout : IDisplayLayout
{
    private readonly Screens _screens;
    private bool _detailsRequested;

    /// <summary>
    /// Creates the layout for <paramref name="screens"/> and forwards <see cref="Screens.Changed"/>.
    /// </summary>
    /// <param name="screens">The window's screens.</param>
    public AvaloniaDisplayLayout(Screens screens)
    {
        _screens = screens ?? throw new ArgumentNullException(nameof(screens));
        _screens.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public IReadOnlyList<DisplayScreen> Screens
    {
        get
        {
            var all = _screens.All;
            var names = all
                .Select((screen, index) => _detailsRequested && !string.IsNullOrWhiteSpace(screen.DisplayName)
                    ? screen.DisplayName!
                    : "screen-" + index)
                .ToList();
            var ids = ScreenIds.Unique(names);
            var list = new List<DisplayScreen>();
            for (var index = 0; index < all.Count; index++)
            {
                var screen = all[index];
                var bounds = screen.Bounds;
                var work = screen.WorkingArea;
                list.Add(new DisplayScreen(
                    ids[index],
                    bounds.X,
                    bounds.Y,
                    bounds.Width,
                    bounds.Height,
                    work.X,
                    work.Y,
                    work.Width,
                    work.Height,
                    screen.IsPrimary,
                    screen.Scaling));
            }

            return list;
        }
    }

    /// <inheritdoc />
    public void RequestScreenDetails()
    {
        _detailsRequested = true;
        _ = _screens.RequestScreenDetails();
    }
}

/// <summary>
/// Moves an operator window onto a screen rectangle. Rectangles are in pixels, and window sizes are in device-independent units.
/// </summary>
public static class WindowPlacement
{
    /// <summary>
    /// Places <paramref name="window"/> on <paramref name="rect"/>.
    /// </summary>
    /// <param name="window">The operator window.</param>
    /// <param name="rect">The work area or the opposite screen, in pixels.</param>
    public static void MoveTo(Window window, ScreenRect rect)
    {
        var scaling = ScalingAt(window, rect);
        window.Position = new PixelPoint(rect.X, rect.Y);
        window.Width = rect.Width / scaling;
        window.Height = rect.Height / scaling;
    }

    /// <summary>
    /// Returns whether <paramref name="window"/> covers <paramref name="rect"/>.
    /// </summary>
    /// <param name="window">The operator window.</param>
    /// <param name="rect">The work area, in pixels.</param>
    /// <returns><see langword="true"/> when the window fills the rectangle.</returns>
    public static bool Fills(Window window, ScreenRect rect)
    {
        if (window.WindowState is WindowState.Maximized or WindowState.FullScreen)
            return true;

        var scaling = ScalingAt(window, rect);
        return window.Position.X == rect.X
            && window.Position.Y == rect.Y
            && Math.Abs(window.Width * scaling - rect.Width) < 2
            && Math.Abs(window.Height * scaling - rect.Height) < 2;
    }

    private static double ScalingAt(Window window, ScreenRect rect) =>
        window.Screens.ScreenFromPoint(new PixelPoint(rect.X, rect.Y))?.Scaling ?? window.DesktopScaling;
}
