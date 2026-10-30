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
using Adoracion.Core.Tests.Support;

namespace Adoracion.Core.Tests.Support;

/// <summary>
/// Checks that temporary directories do not survive the test.
/// </summary>
public class TempDirectoryTests
{
    /// <summary>
    /// Disposing the helper removes the folder created for the test.
    /// </summary>
    [Fact]
    public void Removes_the_folder_after_the_test()
    {
        var directory = new TempDirectory();
        var path = directory.Path;
        File.WriteAllText(Path.Combine(path, "note.txt"), "hymn");

        Assert.True(Directory.Exists(path));

        directory.Dispose();

        Assert.False(Directory.Exists(path));
    }
}
