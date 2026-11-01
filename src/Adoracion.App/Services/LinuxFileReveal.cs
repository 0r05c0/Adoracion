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

using System.Diagnostics;

namespace Adoracion.App.Services;

/// <summary>
/// Opens xdg-open. Tests use a fake and do not start a process.
/// </summary>
public sealed class LinuxFileReveal : IFileReveal
{
    /// <inheritdoc />
    public void Reveal(string path)
    {
        var open = new ProcessStartInfo { FileName = "xdg-open", UseShellExecute = false };
        open.ArgumentList.Add(path);
        Process.Start(open);
    }
}
