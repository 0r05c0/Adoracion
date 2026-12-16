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

namespace Adoracion.Core.Updates;

/// <summary>
/// The result of comparing the running version with the latest release. This value does not install anything.
/// </summary>
/// <param name="IsUpdate">True when the release tag is higher than the running version.</param>
/// <param name="CanApply">True when Windows may install the zip. Linux and Flatpak leave this false.</param>
/// <param name="Tag">The release tag, when the source answered. Null when the check could not reach it.</param>
/// <param name="Package">The Windows zip. The installer is a separate call.</param>
public sealed record UpdateReport(bool IsUpdate, bool CanApply, string? Tag, Uri? Package)
{
    /// <summary>Gets a result that means no update and no install.</summary>
    public static UpdateReport None { get; } = new(false, false, null, null);
}
