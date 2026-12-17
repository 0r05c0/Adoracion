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

using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Refuses to start an access point. macOS and Flatpak use this adapter. The HTTP host still runs.
/// </summary>
public sealed class UnavailableWirelessAccessPoint : IWirelessAccessPoint
{
    /// <inheritdoc />
    public WirelessStart Start() => WirelessStart.Failed("The access point is not available on this system.");

    /// <inheritdoc />
    public void Stop()
    {
    }
}
