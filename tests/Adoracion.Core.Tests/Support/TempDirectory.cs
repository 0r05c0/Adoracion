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

namespace Adoracion.Core.Tests.Support;

/// <summary>
/// Creates a unique directory and deletes it when the test ends.
/// </summary>
public sealed class TempDirectory : IDisposable
{
    /// <summary>
    /// Creates an empty directory under the system temp path.
    /// </summary>
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "adoracion-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>
    /// Gets the absolute path of the temporary directory.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Deletes the directory and its contents.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
