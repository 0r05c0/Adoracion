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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;
using Adoracion.Core.Input;

namespace Adoracion.App.Input;

/// <summary>
/// Translates a window key into <see cref="OperatorHotkeys"/>. Both windows use this on the tunnel pass.
/// </summary>
internal static class WindowHotkey
{
    /// <summary>
    /// Runs a shortcut from <paramref name="e"/>. A text box keeps Space and the arrow keys.
    /// </summary>
    /// <param name="e">The key event from the operator window or the audience window.</param>
    /// <param name="hotkeys">The shared runner. Null ignores the key.</param>
    public static void Handle(KeyEventArgs e, OperatorHotkeys? hotkeys)
    {
        if (hotkeys is null || e.Handled)
            return;

        // The bubble pass is too late: a list marks the arrows handled before the window sees them.
        if (e.Route == RoutingStrategies.Bubble)
            return;

        var key = ToOperatorKey(e.Key);
        var modifiers = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            ? OperatorModifiers.Control
            : OperatorModifiers.None;
        if (!hotkeys.Matches(key, modifiers))
            return;

        if (modifiers == OperatorModifiers.None
            && key is OperatorKey.Space or OperatorKey.Left or OperatorKey.Right or OperatorKey.Up or OperatorKey.Down
            && FocusedElement(e) is TextBox)
            return;

        e.Handled = true;
        _ = hotkeys.ApplyAsync(key, modifiers);
    }

    private static object? FocusedElement(KeyEventArgs e)
    {
        if (e.Source is not Visual visual)
            return null;

        return TopLevel.GetTopLevel(visual)?.FocusManager?.GetFocusedElement();
    }

    private static OperatorKey ToOperatorKey(Key key) => key switch
    {
        Key.Space => OperatorKey.Space,
        Key.Escape => OperatorKey.Escape,
        Key.F => OperatorKey.F,
        Key.S => OperatorKey.S,
        Key.O => OperatorKey.O,
        Key.Up => OperatorKey.Up,
        Key.Down => OperatorKey.Down,
        Key.Left => OperatorKey.Left,
        Key.Right => OperatorKey.Right,
        _ => OperatorKey.Unknown
    };
}
