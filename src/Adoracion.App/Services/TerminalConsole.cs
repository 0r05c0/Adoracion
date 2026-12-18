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
using System.Runtime.InteropServices;

namespace Adoracion.App.Services;

/// <summary>
/// Sends console output to the terminal that started the app. A launch from Explorer or the Start Menu opens no window.
/// </summary>
internal static partial class TerminalConsole
{
    private const int AttachParentProcess = -1;

    /// <summary>
    /// Attaches to the parent console on Windows. Linux already inherits the terminal.
    /// </summary>
    internal static void AttachToParent()
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            // A WinExe starts without a console. This must run before Console is used, because .NET caches its streams.
            AttachConsole(AttachParentProcess);
        }
        catch (Exception)
        {
            // No terminal output is not a reason to stop startup.
        }
    }

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int processId);
}
