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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Adoracion.Core.Displays;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Settings;

namespace Adoracion.App.Services;

/// <summary>
/// Puts the operator window on the control screen and the audience window, full screen, on the other one.
/// </summary>
public sealed class WindowArrangement
{
    private readonly Window _operator;
    private readonly Window _audience;
    private readonly IDisplayLayout _layout;
    private readonly Func<string?> _savedId;
    private readonly ILoggingService _log;
    private ScreenRect? _placedAudience;

    /// <summary>
    /// Creates the arrangement and re-applies it when the display configuration changes.
    /// </summary>
    /// <param name="operatorWindow">The control window.</param>
    /// <param name="audienceWindow">The window the congregation sees.</param>
    /// <param name="layout">The display port.</param>
    /// <param name="savedId">Returns the saved audience screen id.</param>
    /// <param name="log">Receives the screens and the choice, so a wrong placement can be diagnosed.</param>
    /// <param name="settings">A change to <see cref="SettingKeys.SelectedScreen"/> places the windows again.</param>
    public WindowArrangement(
        Window operatorWindow,
        Window audienceWindow,
        IDisplayLayout layout,
        Func<string?> savedId,
        ILoggingService log,
        ISettingsStore settings)
    {
        _operator = operatorWindow ?? throw new ArgumentNullException(nameof(operatorWindow));
        _audience = audienceWindow ?? throw new ArgumentNullException(nameof(audienceWindow));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _savedId = savedId ?? throw new ArgumentNullException(nameof(savedId));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        ArgumentNullException.ThrowIfNull(settings);
        _layout.Changed += (_, _) => Dispatcher.UIThread.Post(Apply);
        settings.SettingChanged += (_, args) =>
        {
            if (args.Key == SettingKeys.SelectedScreen)
                Dispatcher.UIThread.Post(Apply);
        };
    }

    /// <summary>
    /// Moves both windows. With one screen the audience window is left where it is, so it does not cover the operator.
    /// </summary>
    public void Apply()
    {
        _layout.RequestScreenDetails();
        var screens = _layout.Screens;
        var saved = _savedId();
        var plan = DisplayPlacement.Plan(screens, saved);
        _log.Log("Displays: " + string.Join("; ", screens.Select(Describe))
            + ". Saved audience: " + (saved ?? "none")
            + ". Operator: " + Describe(plan.Operator) + ". Audience: " + Describe(plan.Audience) + ".");

        if (plan.Operator is { } area)
            WindowPlacement.MoveTo(_operator, area);

        if (plan.Audience is not { } bounds)
        {
            _placedAudience = null;
            if (_audience.WindowState == WindowState.FullScreen)
                _audience.WindowState = WindowState.Normal;
            return;
        }

        if (_placedAudience == bounds && _audience.WindowState == WindowState.FullScreen)
            return;

        _placedAudience = bounds;
        _audience.WindowState = WindowState.Normal;
        _audience.Position = new PixelPoint(bounds.X, bounds.Y);

        // The move has to land before the window goes full screen, or the window manager fills the old screen.
        Dispatcher.UIThread.Post(() =>
        {
            _audience.WindowState = WindowState.FullScreen;
            _log.Log("Audience window set to full screen at " + _audience.Position + ".");
        });
    }

    private static string Describe(DisplayScreen screen) =>
        screen.Id + " " + screen.X + "," + screen.Y + " " + screen.Width + "x" + screen.Height
        + (screen.IsPrimary ? " primary" : string.Empty);

    private static string Describe(ScreenRect? rect) =>
        rect is { } value ? value.X + "," + value.Y + " " + value.Width + "x" + value.Height : "none";
}
