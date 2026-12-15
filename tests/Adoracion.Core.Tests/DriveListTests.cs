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

using Adoracion.Core.Drives;
using Adoracion.Infrastructure.Drives;

namespace Adoracion.Core.Tests;

/// <summary>
/// USB tab rules. Snapshots stand in for a live device.
/// </summary>
public class DriveListTests
{
    /// <summary>
    /// The system volume stays off the tab, a removed selection clears, and an empty list does not throw.
    /// </summary>
    [Fact]
    public void System_volume_is_excluded_and_a_removed_selection_clears()
    {
        var source = new FakeDrives(
            new DriveVolume("C", "System", "C:\\", isSystem: true),
            new DriveVolume("E", "HYMNS", "E:\\", isSystem: false));
        var list = new DriveList(source);

        list.Refresh();
        list.SelectedId = "E";
        Assert.Single(list.Drives);
        Assert.Equal("E", list.Drives[0].Id);
        Assert.False(list.IsEmpty);

        source.Volumes.Clear();
        list.Refresh();

        Assert.Null(list.SelectedId);
        Assert.Empty(list.Drives);
        Assert.True(list.IsEmpty);
    }

    /// <summary>
    /// Removing the selected volume clears that id. Removing a different volume leaves the selection.
    /// </summary>
    [Fact]
    public void A_removed_selected_volume_clears_while_another_remains()
    {
        var source = new FakeDrives(
            new DriveVolume("E", "HYMNS", "E:\\", isSystem: false),
            new DriveVolume("F", "CHOIR", "F:\\", isSystem: false),
            new DriveVolume("G", "ALTAR", "G:\\", isSystem: false));
        var list = new DriveList(source);

        list.Refresh();
        list.SelectedId = "G";
        source.Volumes.RemoveAll(volume => volume.Id == "F");
        list.Refresh();

        Assert.Equal("G", list.SelectedId);
        Assert.Equal(2, list.Drives.Count);

        source.Volumes.RemoveAll(volume => volume.Id == "G");
        list.Refresh();

        Assert.Null(list.SelectedId);
        var remaining = Assert.Single(list.Drives);
        Assert.Equal("E", remaining.Id);
    }

    /// <summary>
    /// A Windows snapshot keeps a removable disk and a non-system fixed disk.
    /// </summary>
    [Fact]
    public void Windows_snapshot_lists_removable_and_non_system_fixed_disks()
    {
        var source = new WindowsDriveSource(() =>
        [
            new WindowsDriveSource.ProbedDrive("C:\\", "Windows", IsSystem: true, IsRemovable: false, IsFixed: true),
            new WindowsDriveSource.ProbedDrive("D:\\", "Data", IsSystem: false, IsRemovable: false, IsFixed: true),
            new WindowsDriveSource.ProbedDrive("E:\\", "HYMNS", IsSystem: false, IsRemovable: true, IsFixed: false),
            new WindowsDriveSource.ProbedDrive("Z:\\", "Share", IsSystem: false, IsRemovable: false, IsFixed: false)
        ]);

        var roots = source.Snapshot().Select(volume => volume.Root).ToArray();

        Assert.Equal(new[] { "D:\\", "E:\\" }, roots);
    }

    /// <summary>
    /// A Linux snapshot keeps sticks under /media and /run/media. The root mount is not external.
    /// </summary>
    [Fact]
    public void Linux_snapshot_ignores_the_root_mount()
    {
        Assert.False(LinuxDriveSource.IsExternalMount("/"));
        Assert.False(LinuxDriveSource.IsExternalMount("/home"));

        var source = new LinuxDriveSource(() =>
        [
            "/dev/sda1 / ext4 rw 0 0",
            "/dev/sda2 /home ext4 rw 0 0",
            "/dev/sdb1 /media/operator/HYMNS vfat rw 0 0",
            "/dev/sdc1 /run/media/operator/CHOIR ext4 rw 0 0"
        ]);

        var roots = source.Snapshot().Select(volume => volume.Root).ToArray();

        Assert.Equal(new[] { "/media/operator/HYMNS", "/run/media/operator/CHOIR" }, roots);
    }

    private sealed class FakeDrives : IDriveSource
    {
        public FakeDrives(params DriveVolume[] volumes)
        {
            Volumes = volumes.ToList();
        }

        public List<DriveVolume> Volumes { get; }

        public IReadOnlyList<DriveVolume> Snapshot() => Volumes;
    }
}
