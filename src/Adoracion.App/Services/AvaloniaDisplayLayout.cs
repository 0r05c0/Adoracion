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
            var list = new List<DisplayScreen>();
            var index = 0;
            foreach (var screen in _screens.All)
            {
                var id = _detailsRequested && !string.IsNullOrWhiteSpace(screen.DisplayName)
                    ? screen.DisplayName!
                    : "screen-" + index;
                var bounds = screen.Bounds;
                var work = screen.WorkingArea;
                list.Add(new DisplayScreen(
                    id,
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
                index++;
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
/// Moves an operator window onto a screen rectangle.
/// </summary>
public static class WindowPlacement
{
    /// <summary>
    /// Places <paramref name="window"/> on <paramref name="rect"/>.
    /// </summary>
    /// <param name="window">The operator window.</param>
    /// <param name="rect">The work area or the opposite screen.</param>
    public static void MoveTo(Window window, ScreenRect rect)
    {
        window.Position = new PixelPoint(rect.X, rect.Y);
        window.Width = rect.Width;
        window.Height = rect.Height;
    }

    /// <summary>
    /// Fills <paramref name="rect"/> with the audience window and removes its frame.
    /// </summary>
    /// <param name="window">The audience window.</param>
    /// <param name="rect">The audience screen bounds.</param>
    public static void FillScreen(Window window, ScreenRect rect)
    {
        window.WindowState = WindowState.Normal;
        MoveTo(window, rect);
        window.WindowState = WindowState.FullScreen;
    }
}
