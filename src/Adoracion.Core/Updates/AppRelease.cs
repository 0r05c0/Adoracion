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
/// The latest stable GitHub release. The package is the Windows zip, when that asset exists.
/// </summary>
/// <param name="Tag">The release tag, including a leading <c>v</c> when GitHub sends one.</param>
/// <param name="WindowsPackage">The zip the Windows installer downloads. Null when the release has no zip.</param>
public sealed record AppRelease(string Tag, Uri? WindowsPackage);
