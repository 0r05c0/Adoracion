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

using Adoracion.App.Services;

namespace Adoracion.Core.Tests;

/// <summary>
/// The Windows script waits for this process, then copies the new files. The test reads the text and does not run it.
/// </summary>
public class WindowsUpdateScriptTests
{
    /// <summary>
    /// The script names the process, the extracted folder, and the executable to start.
    /// </summary>
    [Fact]
    public void Script_waits_for_the_process_and_copies_the_new_files()
    {
        var script = WindowsUpdateScript.Build(4242, @"C:\update\extracted", @"C:\app\", @"C:\app\Adoracion.App.exe");

        Assert.Contains("tasklist /FI \"PID eq 4242\"", script);
        Assert.Contains("xcopy /y /s /e \"C:\\update\\extracted\\*\" \"C:\\app\\\"", script);
        Assert.Contains("start \"\" \"C:\\app\\Adoracion.App.exe\"", script);
        Assert.Contains("del \"%~f0\"", script);
    }
}
