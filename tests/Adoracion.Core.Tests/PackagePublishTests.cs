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

using System.IO;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the Windows and Linux package contract without publishing.
/// </summary>
public class PackagePublishTests
{
    /// <summary>
    /// The project keeps the macOS runtime identifier, and the publish files ship Windows and Linux only.
    /// </summary>
    [Fact]
    public void Publish_targets_windows_and_linux_and_keeps_the_macos_rid()
    {
        var root = FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Adoracion.App.csproj"));
        var script = File.ReadAllText(Path.Combine(root, "packaging", "publish.sh"));
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "publish.yml"));
        var installer = File.ReadAllText(Path.Combine(root, "packaging", "installer_script.iss"));

        Assert.Contains("win-x64;linux-x64;osx-x64", project, StringComparison.Ordinal);
        Assert.Contains("-r win-x64", script, StringComparison.Ordinal);
        Assert.Contains("-r linux-x64", script, StringComparison.Ordinal);
        Assert.DoesNotContain("osx", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("osx", workflow, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("test -f artifacts/installer/LICENSE", workflow, StringComparison.Ordinal);
        Assert.Contains("test -f artifacts/installer/THIRD-PARTY-NOTICES.md", workflow, StringComparison.Ordinal);
        Assert.Contains("libvlc/", workflow, StringComparison.Ordinal);
        Assert.Contains("The linux tarball must not contain libvlc/.", workflow, StringComparison.Ordinal);
        Assert.Contains("LibVLC engine", installer, StringComparison.Ordinal);
        Assert.Contains("Flags: unchecked", installer, StringComparison.Ordinal);
        Assert.Contains("Types: full", installer, StringComparison.Ordinal);
        Assert.Contains("Name: \"compact\"", installer, StringComparison.Ordinal);
        Assert.Contains("{#PackagePath}", installer, StringComparison.Ordinal);
        Assert.DoesNotContain("{#SourcePath}", installer, StringComparison.Ordinal);
        Assert.Contains("LicenseFile=", installer, StringComparison.Ordinal);
        Assert.Contains("THIRD-PARTY-NOTICES.md", installer, StringComparison.Ordinal);
        Assert.DoesNotContain("linux", installer, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(root, "packaging", "COPYING.LIB")));
    }

    /// <summary>
    /// A version tag compiles the Windows installer and attaches that exe to the GitHub release.
    /// </summary>
    [Fact]
    public void Version_tag_publishes_the_windows_setup_exe()
    {
        var root = FindRepositoryRoot();
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "publish.yml"));

        Assert.Contains("refs/tags/v", workflow, StringComparison.Ordinal);
        Assert.Contains("innosetup", workflow, StringComparison.Ordinal);
        Assert.Contains("Adoracion-Setup-win-x64.exe", workflow, StringComparison.Ordinal);
        Assert.Contains("gh release create", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("osx", workflow, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The desktop project is a Windows application, so opening it does not allocate a console.
    /// </summary>
    [Fact]
    public void App_is_a_windows_desktop_executable()
    {
        var root = FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Adoracion.App.csproj"));

        Assert.Contains("<OutputType>WinExe</OutputType>", project, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }
}
