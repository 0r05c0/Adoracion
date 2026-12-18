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

namespace Adoracion.Infrastructure.Services;

/// <summary>
/// Holds whether the log file is written. The <c>--log</c> flag keeps it on whatever the settings toggle says.
/// </summary>
public sealed class LoggingSwitch
{
    private volatile bool _toggle;

    /// <summary>
    /// Creates the switch with the toggle read at startup.
    /// </summary>
    /// <param name="toggle">The logging toggle read before settings.db opens.</param>
    /// <param name="forced">Whether <c>--log</c> was passed on the command line.</param>
    public LoggingSwitch(bool toggle, bool forced = false)
    {
        _toggle = toggle;
        IsForced = forced;
    }

    /// <summary>
    /// Gets whether <c>--log</c> was passed on the command line.
    /// </summary>
    public bool IsForced { get; }

    /// <summary>
    /// Gets whether the log file is written.
    /// </summary>
    public bool IsEnabled => IsForced || _toggle;

    /// <summary>
    /// Stores the settings toggle. It has no effect on <see cref="IsEnabled"/> while <see cref="IsForced"/> is true.
    /// </summary>
    /// <param name="on">The new toggle value.</param>
    public void SetToggle(bool on) => _toggle = on;
}
