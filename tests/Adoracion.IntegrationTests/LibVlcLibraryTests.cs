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

using Adoracion.Infrastructure.Engines;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Finds the Windows LibVLC package without loading it.
/// </summary>
public class LibVlcLibraryTests
{
    /// <summary>
    /// An empty package folder is ignored. Both libraries in the flat folder are a fallback, and the architecture folder wins when it has both.
    /// </summary>
    [Fact]
    public void Windows_directory_requires_both_libraries()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-vlc-" + Guid.NewGuid().ToString("N"));
        try
        {
            var candidates = LibVlcLibrary.WindowsCandidateDirectories(root).ToArray();
            var packaged = candidates[0];
            var flat = candidates[1];
            Directory.CreateDirectory(packaged);
            Assert.Null(LibVlcLibrary.FindWindowsDirectory(root));

            Directory.CreateDirectory(flat);
            File.WriteAllBytes(Path.Combine(flat, "libvlc.dll"), []);
            File.WriteAllBytes(Path.Combine(flat, "libvlccore.dll"), []);
            Assert.Equal(flat, LibVlcLibrary.FindWindowsDirectory(root));

            File.WriteAllBytes(Path.Combine(packaged, "libvlc.dll"), []);
            Assert.Equal(flat, LibVlcLibrary.FindWindowsDirectory(root));

            File.WriteAllBytes(Path.Combine(packaged, "libvlccore.dll"), []);
            Assert.Equal(packaged, LibVlcLibrary.FindWindowsDirectory(root));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Linux loads the runtime soname. The unversioned dev symlink is the second try. Other libraries are left to the default loader.
    /// </summary>
    [Fact]
    public void Linux_import_uses_the_runtime_soname()
    {
        Assert.Equal(["libvlc.so.5", "libvlc.so"], LibVlcLibrary.LinuxImportCandidates("libvlc"));
        Assert.Equal(["libvlccore.so.9", "libvlccore.so"], LibVlcLibrary.LinuxImportCandidates("libvlccore"));
        Assert.Empty(LibVlcLibrary.LinuxImportCandidates("libpulse"));
        Assert.Contains("/usr/lib/aarch64-linux-gnu/libvlc.so.5", LibVlcLibrary.LinuxLibraryFiles());
        Assert.Contains("/usr/lib/x86_64-linux-gnu/libvlc.so.5", LibVlcLibrary.LinuxLibraryFiles());
    }

    /// <summary>
    /// A folder that does not contain both libraries is left alone, including on Windows.
    /// </summary>
    [Fact]
    public void Prepare_rejects_a_folder_without_the_libraries()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-vlc-empty-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.False(LibVlcLibrary.PrepareWindows(root));
        }
        finally
        {
            Directory.Delete(root);
        }
    }
}
