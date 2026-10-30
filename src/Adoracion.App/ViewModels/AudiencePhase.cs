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

namespace Adoracion.App.ViewModels;

/// <summary>
/// What the audience window is showing.
/// </summary>
public enum AudiencePhase
{
    /// <summary>Nothing is on the audience window.</summary>
    Idle,

    /// <summary>A still image is showing.</summary>
    ImageShowing,

    /// <summary>A still image is fading toward the next one.</summary>
    ImageFading,

    /// <summary>A video is playing on the audience surface.</summary>
    VideoPlaying
}
