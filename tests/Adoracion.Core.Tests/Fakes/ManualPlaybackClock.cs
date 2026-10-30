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
using Adoracion.Core.Scheduling;

namespace Adoracion.Core.Tests.Fakes;

/// <summary>
/// A playback clock the test advances by hand.
/// </summary>
public sealed class ManualPlaybackClock : IPlaybackClock
{
    private Action? _tick;

    /// <summary>
    /// Gets whether <see cref="Start"/> was called and <see cref="Stop"/> has not.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Remembers <paramref name="tick"/> until <see cref="Stop"/>.
    /// </summary>
    /// <param name="tick">The work for one interval.</param>
    public void Start(Action tick)
    {
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));
        IsRunning = true;
    }

    /// <summary>
    /// Ignores later calls to <see cref="Tick"/>.
    /// </summary>
    public void Stop() => IsRunning = false;

    /// <summary>
    /// Runs one interval when the clock is running.
    /// </summary>
    public void Tick()
    {
        if (IsRunning)
            _tick?.Invoke();
    }
}
