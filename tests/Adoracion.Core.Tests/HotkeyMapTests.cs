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

using Adoracion.Core.Input;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the operator shortcut map.
/// </summary>
public class HotkeyMapTests
{
    /// <summary>
    /// Each documented shortcut returns its action.
    /// </summary>
    [Fact]
    public void Each_shortcut_returns_its_action()
    {
        Assert.Equal(OperatorAction.PlayPause, HotkeyMap.Find(OperatorKey.Space, OperatorModifiers.None)?.Action);
        Assert.Equal(OperatorAction.StopOrClearSearch, HotkeyMap.Find(OperatorKey.Escape, OperatorModifiers.None)?.Action);
        Assert.Equal(OperatorAction.FocusLibrarySearch, HotkeyMap.Find(OperatorKey.F, OperatorModifiers.Control)?.Action);
        Assert.Equal(OperatorAction.SavePlaylist, HotkeyMap.Find(OperatorKey.S, OperatorModifiers.Control)?.Action);
        Assert.Equal(OperatorAction.OpenPlaylist, HotkeyMap.Find(OperatorKey.O, OperatorModifiers.Control)?.Action);
        Assert.Equal(OperatorAction.VolumeUp, HotkeyMap.Find(OperatorKey.Up, OperatorModifiers.None)?.Action);
        Assert.Equal(OperatorAction.VolumeDown, HotkeyMap.Find(OperatorKey.Down, OperatorModifiers.None)?.Action);

        var back = HotkeyMap.Find(OperatorKey.Left, OperatorModifiers.None);
        var forward = HotkeyMap.Find(OperatorKey.Right, OperatorModifiers.None);
        Assert.Equal(OperatorAction.SeekBack, back?.Action);
        Assert.Equal(OperatorAction.SeekForward, forward?.Action);
        Assert.Equal(HotkeyMap.SeekStepMilliseconds, back?.SeekMilliseconds);
        Assert.Equal(5000, forward?.SeekMilliseconds);
    }

    /// <summary>
    /// A shortcut key without its modifier is not a command.
    /// </summary>
    [Fact]
    public void A_key_without_its_modifier_returns_no_action()
    {
        Assert.Null(HotkeyMap.Find(OperatorKey.F, OperatorModifiers.None));
        Assert.Null(HotkeyMap.Find(OperatorKey.S, OperatorModifiers.None));
        Assert.Null(HotkeyMap.Find(OperatorKey.O, OperatorModifiers.None));
        Assert.Null(HotkeyMap.Find(OperatorKey.Space, OperatorModifiers.Control));
    }

    /// <summary>
    /// A key that is not in the shortcut table returns no action.
    /// </summary>
    [Fact]
    public void An_unknown_key_returns_no_action()
    {
        Assert.Null(HotkeyMap.Find(OperatorKey.Unknown, OperatorModifiers.None));
        Assert.Null(HotkeyMap.Find(OperatorKey.Unknown, OperatorModifiers.Control));
    }

    /// <summary>
    /// The settings list and the key map are the same shortcuts.
    /// </summary>
    [Fact]
    public void The_shortcut_list_matches_the_map()
    {
        Assert.Equal(9, HotkeyMap.Shortcuts.Count);
        foreach (var shortcut in HotkeyMap.Shortcuts)
            Assert.Equal(shortcut.Match, HotkeyMap.Find(shortcut.Key, shortcut.Modifiers)!.Value);
    }
}
