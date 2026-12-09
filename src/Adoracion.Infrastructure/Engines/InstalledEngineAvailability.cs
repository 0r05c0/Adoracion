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
using System.IO;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Finds the optional LibVLC install. Windows looks for libvlc.dll and libvlccore.dll beside the app. Linux looks for the system library. Flatpak has neither.
/// </summary>
public sealed class InstalledEngineAvailability : Adoracion.Core.Media.IEngineAvailability
{
    private readonly string _contentRoot;
    private readonly string _platform;
    private readonly Func<string, string?> _environment;
    private readonly Func<string, bool> _pathExists;

    /// <summary>
    /// Creates a probe for the current operating system.
    /// </summary>
    /// <param name="contentRoot">The directory that contains the app.</param>
    public InstalledEngineAvailability(string contentRoot)
        : this(
            contentRoot,
            OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsLinux() ? "linux" : "other",
            Environment.GetEnvironmentVariable,
            path => Directory.Exists(path) || File.Exists(path))
    {
    }

    /// <summary>
    /// Creates a probe with the filesystem and environment supplied by the caller.
    /// </summary>
    /// <param name="contentRoot">The directory that contains the app.</param>
    /// <param name="platform">"windows", "linux", or another name.</param>
    /// <param name="environment">Reads an environment variable.</param>
    /// <param name="pathExists">Returns whether a file or directory exists.</param>
    public InstalledEngineAvailability(
        string contentRoot,
        string platform,
        Func<string, string?> environment,
        Func<string, bool> pathExists)
    {
        _contentRoot = contentRoot ?? throw new ArgumentNullException(nameof(contentRoot));
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _pathExists = pathExists ?? throw new ArgumentNullException(nameof(pathExists));
    }

    /// <summary>
    /// Gets whether LibVLC can be offered.
    /// </summary>
    public bool IsLibVlcAvailable
    {
        get
        {
            if (!string.IsNullOrEmpty(_environment("FLATPAK_ID")))
                return false;

            if (string.Equals(_platform, "windows", StringComparison.OrdinalIgnoreCase))
                return LibVlcLibrary.FindWindowsDirectory(_contentRoot, _pathExists) is not null;

            if (string.Equals(_platform, "linux", StringComparison.OrdinalIgnoreCase))
            {
                return _pathExists("/usr/lib/x86_64-linux-gnu/libvlc.so.5")
                    || _pathExists("/usr/lib/libvlc.so.5")
                    || _pathExists("/usr/lib64/libvlc.so.5");
            }

            return false;
        }
    }
}
