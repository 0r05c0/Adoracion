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

namespace Adoracion.Core.Updates;

/// <summary>
/// Where the update check is running. Windows may install. Linux and Flatpak only report a newer tag.
/// </summary>
public enum UpdateChannel
{
    /// <summary>A Windows build. A newer release with a zip can be installed.</summary>
    Windows,

    /// <summary>A plain Linux build. The check reports a newer tag and does not install.</summary>
    Linux,

    /// <summary>A Flatpak build. The check reports a newer tag. Flatpak installs the update.</summary>
    Flatpak
}
