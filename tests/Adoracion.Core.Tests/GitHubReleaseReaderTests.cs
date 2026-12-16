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

using Adoracion.Core.Updates;
using Adoracion.Infrastructure.Updates;

namespace Adoracion.Core.Tests;

/// <summary>
/// The latest-release document yields the tag and the Windows zip. The setup exe and the Linux tarball are not the package.
/// </summary>
public class GitHubReleaseReaderTests
{
    private const string Latest = """
        {
          "tag_name": "v0.0.0.4",
          "assets": [
            {
              "name": "Adoracion-linux-x64.tar.gz",
              "browser_download_url": "https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.4/Adoracion-linux-x64.tar.gz"
            },
            {
              "name": "Adoracion-Setup-win-x64.exe",
              "browser_download_url": "https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.4/Adoracion-Setup-win-x64.exe"
            },
            {
              "name": "Adoracion-win-x64.zip",
              "browser_download_url": "https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.4/Adoracion-win-x64.zip"
            }
          ]
        }
        """;

    /// <summary>
    /// The tag stays as GitHub sent it, and the zip is the only install package.
    /// </summary>
    [Fact]
    public void Latest_document_keeps_the_tag_and_the_zip()
    {
        var release = GitHubReleaseReader.Read(Latest);

        Assert.Equal("v0.0.0.4", release.Tag);
        Assert.Equal(
            "https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.4/Adoracion-win-x64.zip",
            release.WindowsPackage?.AbsoluteUri);
        Assert.Equal(
            "https://api.github.com/repos/0r05c0/Experimental-adoracion/releases/latest",
            ReleaseCatalog.LatestApi.AbsoluteUri);
    }
}
