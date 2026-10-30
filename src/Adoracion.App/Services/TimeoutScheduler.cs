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
using System.Threading.Tasks;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.Services;

/// <summary>
/// Waits, then posts the hide action onto the operator thread.
/// </summary>
public sealed class TimeoutScheduler : IUiScheduler
{
    private readonly IUiScheduler _scheduler;
    private readonly TimeSpan _delay;

    /// <summary>
    /// Creates a scheduler that waits <paramref name="delay"/> before posting.
    /// </summary>
    /// <param name="scheduler">The operator-thread scheduler.</param>
    /// <param name="delay">How long the overlay controls stay visible.</param>
    public TimeoutScheduler(IUiScheduler scheduler, TimeSpan delay)
    {
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _delay = delay;
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        _ = Wait(action);
    }

    private async Task Wait(Action action)
    {
        await Task.Delay(_delay);
        _scheduler.Post(action);
    }
}
