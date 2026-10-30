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
using Avalonia.Threading;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.Services;

/// <summary>
/// Posts transport updates onto the Avalonia operator thread.
/// </summary>
public sealed class AvaloniaUiScheduler : IUiScheduler
{
    /// <summary>
    /// Queues <paramref name="action"/> on the UI thread.
    /// </summary>
    /// <param name="action">The work to run.</param>
    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
