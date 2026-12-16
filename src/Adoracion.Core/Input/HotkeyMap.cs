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

namespace Adoracion.Core.Input;

/// <summary>
/// A keyboard key the operator can press. The view translates the toolkit key into this value.
/// </summary>
public enum OperatorKey
{
    /// <summary>A key that has no shortcut.</summary>
    Unknown,

    /// <summary>The space bar.</summary>
    Space,

    /// <summary>The escape key.</summary>
    Escape,

    /// <summary>The F key.</summary>
    F,

    /// <summary>The S key.</summary>
    S,

    /// <summary>The O key.</summary>
    O,

    /// <summary>The up arrow.</summary>
    Up,

    /// <summary>The down arrow.</summary>
    Down,

    /// <summary>The left arrow.</summary>
    Left,

    /// <summary>The right arrow.</summary>
    Right
}

/// <summary>
/// Modifier keys that change a shortcut. The view translates the toolkit modifiers into this value.
/// </summary>
public enum OperatorModifiers
{
    /// <summary>No modifier is held.</summary>
    None = 0,

    /// <summary>Control is held.</summary>
    Control = 1
}

/// <summary>
/// An operator command chosen by <see cref="HotkeyMap"/>.
/// </summary>
public enum OperatorAction
{
    /// <summary>Play or pause the current media.</summary>
    PlayPause,

    /// <summary>Stop playback, or clear the library search when it has focus.</summary>
    StopOrClearSearch,

    /// <summary>Move focus to the library search box.</summary>
    FocusLibrarySearch,

    /// <summary>Save the current playlist.</summary>
    SavePlaylist,

    /// <summary>Open a saved playlist.</summary>
    OpenPlaylist,

    /// <summary>Raise the volume.</summary>
    VolumeUp,

    /// <summary>Lower the volume.</summary>
    VolumeDown,

    /// <summary>Seek backward.</summary>
    SeekBack,

    /// <summary>Seek forward.</summary>
    SeekForward
}

/// <summary>
/// The action for one shortcut, including a seek distance when the action moves the playhead.
/// </summary>
/// <param name="Action">The command to run.</param>
/// <param name="SeekMilliseconds">How far to seek, or zero when the action does not seek.</param>
public readonly record struct HotkeyMatch(OperatorAction Action, int SeekMilliseconds = 0);

/// <summary>
/// One operator shortcut and the action it runs.
/// </summary>
/// <param name="Key">The key the operator presses.</param>
/// <param name="Modifiers">The modifiers held with that key.</param>
/// <param name="Match">The action, including a seek distance when the action moves the playhead.</param>
public readonly record struct OperatorShortcut(OperatorKey Key, OperatorModifiers Modifiers, HotkeyMatch Match);

/// <summary>
/// Maps a key and its modifiers to an operator action. It does not use a UI toolkit.
/// </summary>
public static class HotkeyMap
{
    /// <summary>
    /// Gets the seek distance for the left and right arrows, in milliseconds.
    /// </summary>
    public const int SeekStepMilliseconds = 5000;

    /// <summary>
    /// Gets the shortcuts in the order shown on the playback settings page.
    /// </summary>
    public static IReadOnlyList<OperatorShortcut> Shortcuts { get; } =
    [
        new(OperatorKey.Space, OperatorModifiers.None, new HotkeyMatch(OperatorAction.PlayPause)),
        new(OperatorKey.Escape, OperatorModifiers.None, new HotkeyMatch(OperatorAction.StopOrClearSearch)),
        new(OperatorKey.F, OperatorModifiers.Control, new HotkeyMatch(OperatorAction.FocusLibrarySearch)),
        new(OperatorKey.S, OperatorModifiers.Control, new HotkeyMatch(OperatorAction.SavePlaylist)),
        new(OperatorKey.O, OperatorModifiers.Control, new HotkeyMatch(OperatorAction.OpenPlaylist)),
        new(OperatorKey.Up, OperatorModifiers.None, new HotkeyMatch(OperatorAction.VolumeUp)),
        new(OperatorKey.Down, OperatorModifiers.None, new HotkeyMatch(OperatorAction.VolumeDown)),
        new(OperatorKey.Left, OperatorModifiers.None, new HotkeyMatch(OperatorAction.SeekBack, SeekStepMilliseconds)),
        new(OperatorKey.Right, OperatorModifiers.None, new HotkeyMatch(OperatorAction.SeekForward, SeekStepMilliseconds))
    ];

    /// <summary>
    /// Returns the action for <paramref name="key"/> and <paramref name="modifiers"/>, or null when the combination is not a shortcut.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    /// <returns>The matching action, or null.</returns>
    public static HotkeyMatch? Find(OperatorKey key, OperatorModifiers modifiers)
    {
        foreach (var shortcut in Shortcuts)
        {
            if (shortcut.Key == key && shortcut.Modifiers == modifiers)
                return shortcut.Match;
        }

        return null;
    }
}
