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
using System.Threading;
using Avalonia.Threading;
using Adoracion.App.ViewModels;

namespace Adoracion.UITests;

/// <summary>
/// Waits until the focused library tab has finished scanning and the headless dispatcher has applied that result.
/// </summary>
internal static class LibraryWait
{
    /// <summary>
    /// Pumps the dispatcher until <paramref name="viewModel"/> has loaded the focused tab.
    /// </summary>
    /// <param name="viewModel">The library under test.</param>
    public static void UntilLoaded(LibraryViewModel viewModel)
    {
        var end = Environment.TickCount64 + 10_000;
        while (viewModel.SelectedTab is { IsLoaded: false } or { IsLoading: true } && Environment.TickCount64 < end)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }

        Dispatcher.UIThread.RunJobs();
        if (viewModel.SelectedTab is { IsLoaded: false } or { IsLoading: true })
            throw new TimeoutException("The focused library tab did not finish loading.");
    }
}
