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
/// Posts work onto the thread that owns the operator surface. The view supplies the toolkit implementation.
/// </summary>
public interface IUiScheduler
{
    /// <summary>
    /// Runs <paramref name="action"/> on the operator thread.
    /// </summary>
    /// <param name="action">The work to run.</param>
    void Post(Action action);
}

/// <summary>
/// Runs posted work immediately on the calling thread.
/// </summary>
public sealed class ImmediateScheduler : IUiScheduler
{
    /// <summary>
    /// Invokes <paramref name="action"/> before returning.
    /// </summary>
    /// <param name="action">The work to run.</param>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
    }
}
