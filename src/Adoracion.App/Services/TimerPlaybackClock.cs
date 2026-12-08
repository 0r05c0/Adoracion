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
using System.Timers;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.Services;

/// <summary>
/// Polls playback position on a timer and posts each tick to the operator thread.
/// </summary>
public sealed class TimerPlaybackClock : IPlaybackClock, IDisposable
{
    private readonly IUiScheduler _scheduler;
    private readonly Timer _timer;
    private Action? _tick;
    private bool _disposed;

    /// <summary>
    /// Creates a clock that ticks every <paramref name="intervalMilliseconds"/>.
    /// </summary>
    /// <param name="scheduler">The operator-thread scheduler.</param>
    /// <param name="intervalMilliseconds">The time between ticks. 250 is the transport interval.</param>
    public TimerPlaybackClock(IUiScheduler scheduler, int intervalMilliseconds = 250)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intervalMilliseconds);
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _timer = new Timer(intervalMilliseconds) { AutoReset = true };
        _timer.Elapsed += OnElapsed;
    }

    /// <summary>
    /// Starts posting <paramref name="tick"/>.
    /// </summary>
    /// <param name="tick">The work for one interval.</param>
    public void Start(Action tick)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));
        _timer.Start();
    }

    /// <summary>
    /// Stops further ticks.
    /// </summary>
    public void Stop() => _timer.Stop();

    /// <summary>
    /// Stops the timer.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _timer.Elapsed -= OnElapsed;
        _timer.Stop();
        _timer.Dispose();
    }

    private void OnElapsed(object? sender, ElapsedEventArgs e)
    {
        var tick = _tick;
        if (tick is not null)
            _scheduler.Post(tick);
    }
}
