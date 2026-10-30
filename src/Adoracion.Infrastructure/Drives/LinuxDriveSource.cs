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
using System.Collections.Generic;
using System.IO;
using Adoracion.Core.Drives;

namespace Adoracion.Infrastructure.Drives;

/// <summary>
/// Lists mounts under <c>/media</c> and <c>/run/media</c>. The root filesystem is not external.
/// </summary>
public sealed class LinuxDriveSource : IDriveSource
{
    private readonly Func<IEnumerable<string>> _readMounts;

    /// <summary>
    /// Creates a source that reads <c>/proc/mounts</c> on Linux and returns nothing elsewhere.
    /// </summary>
    public LinuxDriveSource()
        : this(ReadLive)
    {
    }

    /// <summary>
    /// Creates a source that parses <paramref name="readMounts"/> instead of the live table.
    /// </summary>
    /// <param name="readMounts">Mount lines, or mount paths. Tests pass a sample.</param>
    public LinuxDriveSource(Func<IEnumerable<string>> readMounts)
    {
        _readMounts = readMounts ?? throw new ArgumentNullException(nameof(readMounts));
    }

    /// <summary>
    /// Returns whether <paramref name="mount"/> is an external Linux mount.
    /// </summary>
    /// <param name="mount">The mount path.</param>
    /// <returns>True for a path under <c>/media</c> or <c>/run/media</c>.</returns>
    public static bool IsExternalMount(string? mount)
    {
        if (string.IsNullOrWhiteSpace(mount) || mount == "/")
            return false;

        return mount.StartsWith("/media/", StringComparison.Ordinal)
            || mount.StartsWith("/run/media/", StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public IReadOnlyList<DriveVolume> Snapshot()
    {
        var listed = new List<DriveVolume>();
        foreach (var line in _readMounts())
        {
            var mount = MountPoint(line);
            if (!IsExternalMount(mount))
                continue;

            listed.Add(new DriveVolume(mount, Path.GetFileName(mount), mount, isSystem: false));
        }

        return listed;
    }

    private static string MountPoint(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var mount = parts.Length >= 2 ? parts[1] : line;
        return mount.Replace("\\040", " ", StringComparison.Ordinal);
    }

    private static IEnumerable<string> ReadLive()
    {
        if (!OperatingSystem.IsLinux() || !File.Exists("/proc/mounts"))
            return [];

        return File.ReadAllLines("/proc/mounts");
    }
}
