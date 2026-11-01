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

namespace Adoracion.Core.Drives;

/// <summary>
/// One volume the USB tab can list. The adapter decides which disks are external.
/// </summary>
public sealed class DriveVolume
{
    /// <summary>
    /// Creates a volume.
    /// </summary>
    /// <param name="id">The stable id. A removed id clears the selection.</param>
    /// <param name="name">The label the operator sees.</param>
    /// <param name="root">The mount path or drive root.</param>
    /// <param name="isSystem">True for the system volume. The USB tab hides it.</param>
    public DriveVolume(string id, string name, string root, bool isSystem)
    {
        Id = id;
        Name = name;
        Root = root;
        IsSystem = isSystem;
    }

    /// <summary>
    /// Gets the stable id.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the label.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the mount path or drive root.
    /// </summary>
    public string Root { get; }

    /// <summary>
    /// Gets a value indicating whether this is the system volume.
    /// </summary>
    public bool IsSystem { get; }
}
