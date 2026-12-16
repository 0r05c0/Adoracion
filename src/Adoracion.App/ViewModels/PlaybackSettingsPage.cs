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
/// The playback settings page. It shows the general settings, and a change is stored when it happens.
/// </summary>
/// <param name="Settings">Logging, crossfade, the forward skip, the media engine, and the language draft.</param>
public sealed record PlaybackSettingsPage(GeneralSettingsViewModel Settings);
