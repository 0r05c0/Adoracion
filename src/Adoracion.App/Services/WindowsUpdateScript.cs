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

namespace Adoracion.App.Services;

/// <summary>
/// The Windows script that copies a downloaded build after this process exits. Tests read the text and do not run it.
/// </summary>
public static class WindowsUpdateScript
{
    /// <summary>
    /// Builds the script. It waits until <paramref name="processId"/> is gone, copies the new files, and starts the app again.
    /// </summary>
    /// <param name="processId">The running process. The copy waits until that process has exited.</param>
    /// <param name="sourceDirectory">The extracted release.</param>
    /// <param name="destinationDirectory">The folder of the running build.</param>
    /// <param name="executablePath">The executable to start after the copy.</param>
    /// <returns>The batch script.</returns>
    public static string Build(int processId, string sourceDirectory, string destinationDirectory, string executablePath)
    {
        return "@echo off\r\n"
            + ":wait\r\n"
            + $"tasklist /FI \"PID eq {processId}\" 2>NUL | find /I /N \"{processId}\" >NUL\r\n"
            + "if \"%ERRORLEVEL%\"==\"0\" (\r\n"
            + "    timeout /t 1 /nobreak >nul\r\n"
            + "    goto wait\r\n"
            + ")\r\n"
            + $"xcopy /y /s /e \"{sourceDirectory}\\*\" \"{destinationDirectory}\"\r\n"
            + $"start \"\" \"{executablePath}\"\r\n"
            + "del \"%~f0\"\r\n";
    }
}
