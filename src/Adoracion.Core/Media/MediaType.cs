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
/// Classifies a file by its extension.
/// </summary>
public enum MediaType
{
    /// <summary>
    /// The extension is missing or not a known media extension.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// A still image.
    /// </summary>
    Image,

    /// <summary>
    /// An audio file.
    /// </summary>
    Audio,

    /// <summary>
    /// A video file.
    /// </summary>
    Video
}
