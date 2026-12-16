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

namespace Adoracion.Core.Shell;

/// <summary>
/// Publishes now playing to the system media session and reports shell commands.
/// Windows uses System Media Transport Controls. Linux uses MPRIS. macOS uses a service that does nothing.
/// </summary>
public interface ISystemMediaService
{
    /// <summary>
    /// Shows <paramref name="snapshot"/> in the session.
    /// </summary>
    /// <param name="snapshot">The state, title, playhead, and which controls are enabled.</param>
    void Publish(SystemMediaSnapshot snapshot);

    /// <summary>
    /// Returns the session to stopped with no title and disables every control.
    /// </summary>
    void Clear();

    /// <summary>
    /// Occurs when the shell sends a command. The call may arrive off the operator thread.
    /// </summary>
    event EventHandler<SystemMediaCommand>? CommandRequested;
}
