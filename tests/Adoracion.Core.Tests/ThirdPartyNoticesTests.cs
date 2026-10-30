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
using System.Linq;
using System.Xml.Linq;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks that the license files cover the packages the app projects reference.
/// </summary>
public class ThirdPartyNoticesTests
{
    /// <summary>
    /// License files exist, and every shipped package id is named in the notices.
    /// </summary>
    [Fact]
    public void License_files_name_every_shipped_package()
    {
        var root = FindRepositoryRoot();
        var licensePath = Path.Combine(root, "LICENSE");
        var noticesPath = Path.Combine(root, "THIRD-PARTY-NOTICES.md");
        var readmePath = Path.Combine(root, "README.md");

        Assert.True(File.Exists(licensePath), "LICENSE is missing.");
        Assert.True(File.Exists(noticesPath), "THIRD-PARTY-NOTICES.md is missing.");

        var license = File.ReadAllText(licensePath);
        Assert.Contains("GNU GENERAL PUBLIC LICENSE", license, StringComparison.Ordinal);
        Assert.Contains("Version 3", license, StringComparison.Ordinal);

        var readme = File.ReadAllText(readmePath);
        Assert.Contains("GPL-3.0-or-later", readme, StringComparison.Ordinal);

        var notices = File.ReadAllText(noticesPath);
        string[] projects =
        [
            Path.Combine(root, "src", "Adoracion.App", "Adoracion.App.csproj"),
            Path.Combine(root, "src", "Adoracion.Core", "Adoracion.Core.csproj"),
            Path.Combine(root, "src", "Adoracion.Infrastructure", "Adoracion.Infrastructure.csproj")
        ];

        var packageIds = projects
            .SelectMany(ReadPackageIds)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(packageIds);

        foreach (var packageId in packageIds)
        {
            Assert.Contains(packageId, notices, StringComparison.Ordinal);
        }
    }

    private static IEnumerable<string> ReadPackageIds(string projectPath)
    {
        var document = XDocument.Load(projectPath);
        return document
            .Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }
}
