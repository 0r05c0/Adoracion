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

namespace Adoracion.Core.Media;

/// <summary>
/// Which playback engine the operator asked for.
/// </summary>
public enum MediaEngineKind
{
    /// <summary>Media Foundation on Windows, or GStreamer on Linux.</summary>
    Native,

    /// <summary>The optional LibVLC engine.</summary>
    LibVlc
}

/// <summary>
/// Reports whether the optional LibVLC engine can start.
/// </summary>
public interface IEngineAvailability
{
    /// <summary>
    /// Gets whether LibVLC is present and allowed. Flatpak never allows it.
    /// </summary>
    bool IsLibVlcAvailable { get; }
}
