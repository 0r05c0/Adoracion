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
/// Lists removable disks and non-system fixed disks. Tests pass a snapshot and do not need a USB device.
/// </summary>
public sealed class WindowsDriveSource : IDriveSource
{
    private readonly Func<IReadOnlyList<ProbedDrive>> _probe;

    /// <summary>
    /// Creates a source that reads live disks on Windows and returns nothing elsewhere.
    /// </summary>
    public WindowsDriveSource()
        : this(ReadLive)
    {
    }

    /// <summary>
    /// Creates a source that lists <paramref name="probe"/> instead of live disks.
    /// </summary>
    /// <param name="probe">The sample snapshot.</param>
    public WindowsDriveSource(Func<IReadOnlyList<ProbedDrive>> probe)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
    }

    /// <inheritdoc />
    public IReadOnlyList<DriveVolume> Snapshot()
    {
        var listed = new List<DriveVolume>();
        foreach (var drive in _probe())
        {
            if (drive.IsSystem || (!drive.IsRemovable && !drive.IsFixed))
                continue;

            listed.Add(new DriveVolume(drive.Root, drive.Name, drive.Root, isSystem: false));
        }

        return listed;
    }

    private static IReadOnlyList<ProbedDrive> ReadLive()
    {
        if (!OperatingSystem.IsWindows())
            return [];

        var system = Path.GetPathRoot(Environment.SystemDirectory) ?? string.Empty;
        var found = new List<ProbedDrive>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            var root = drive.Name;
            var removable = drive.DriveType == DriveType.Removable;
            var fixedDisk = drive.DriveType == DriveType.Fixed;
            var systemDisk = string.Equals(root, system, StringComparison.OrdinalIgnoreCase);
            var label = root;
            try
            {
                if (drive.IsReady)
                    label = drive.VolumeLabel;
            }
            catch (IOException)
            {
                label = root;
            }

            found.Add(new ProbedDrive(root, label, systemDisk, removable, fixedDisk));
        }

        return found;
    }

    /// <summary>
    /// One disk in a Windows snapshot.
    /// </summary>
    /// <param name="Root">The drive root, such as <c>E:\</c>.</param>
    /// <param name="Name">The volume label.</param>
    /// <param name="IsSystem">True when the root is the system volume.</param>
    /// <param name="IsRemovable">True for a USB stick.</param>
    /// <param name="IsFixed">True for a fixed disk.</param>
    public readonly record struct ProbedDrive(string Root, string Name, bool IsSystem, bool IsRemovable, bool IsFixed);
}
