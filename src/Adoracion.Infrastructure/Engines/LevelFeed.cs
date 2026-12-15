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

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Holds the latest visualizer levels for one engine. Stop and pause clear them.
/// </summary>
internal sealed class LevelFeed
{
    private readonly object _gate = new();
    private double[] _levels = [];
    private long _lastTicks;

    /// <summary>Gets the levels last published. Empty after <see cref="Clear"/>.</summary>
    public IReadOnlyList<double> Levels => _levels;

    /// <summary>Occurs when <see cref="Levels"/> changes.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Stores <paramref name="levels"/> and notifies listeners. Calls closer than 40 ms are dropped so the UI is not flooded.
    /// </summary>
    /// <param name="levels">Levels from 0 to 1.</param>
    public void Publish(double[] levels)
    {
        EventHandler? changed;
        lock (_gate)
        {
            var now = Environment.TickCount64;
            if (now - _lastTicks < 40)
                return;

            _lastTicks = now;
            _levels = levels ?? [];
            changed = Changed;
        }

        changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Drops the levels. A second clear does nothing.
    /// </summary>
    public void Clear()
    {
        EventHandler? changed;
        lock (_gate)
        {
            if (_levels.Length == 0)
                return;

            _lastTicks = 0;
            _levels = [];
            changed = Changed;
        }

        changed?.Invoke(this, EventArgs.Empty);
    }
}
