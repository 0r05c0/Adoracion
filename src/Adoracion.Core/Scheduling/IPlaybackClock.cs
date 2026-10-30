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

namespace Adoracion.Core.Scheduling;

/// <summary>
/// Ticks while media is playing so the transport can read the playhead.
/// </summary>
public interface IPlaybackClock
{
    /// <summary>
    /// Starts calling <paramref name="tick"/> on each interval.
    /// </summary>
    /// <param name="tick">The work for one interval. The clock may call it off the operator thread.</param>
    void Start(Action tick);

    /// <summary>
    /// Stops further ticks.
    /// </summary>
    void Stop();
}
