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
using System.Diagnostics;
using System.IO;

namespace Adoracion.App.Services;

/// <summary>
/// Opens Explorer on Windows and xdg-open on Linux. Tests use a fake and do not start a process.
/// </summary>
public sealed class DesktopFileReveal : IFileReveal
{
    /// <inheritdoc />
    public void Reveal(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            var info = new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true };
            info.ArgumentList.Add(Directory.Exists(path) ? path : "/select," + path);
            Process.Start(info);
            return;
        }

        var open = new ProcessStartInfo { FileName = "xdg-open", UseShellExecute = false };
        open.ArgumentList.Add(path);
        Process.Start(open);
    }
}
