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

using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Maps a System Media Transport Controls button to a command. Record, seek-skip, and channel buttons are ignored.
/// </summary>
internal static class SystemMediaButtons
{
    /// <summary>
    /// Returns the command for <paramref name="button"/>, or null when the button is not transport.
    /// </summary>
    /// <param name="button">The <c>SystemMediaTransportControlsButton</c> value.</param>
    /// <returns>Play is 0, pause is 1, stop is 2, next is 6, and previous is 7.</returns>
    internal static SystemMediaCommandKind? Decode(int button) => button switch
    {
        0 => SystemMediaCommandKind.Play,
        1 => SystemMediaCommandKind.Pause,
        2 => SystemMediaCommandKind.Stop,
        6 => SystemMediaCommandKind.Next,
        7 => SystemMediaCommandKind.Previous,
        _ => null
    };
}
