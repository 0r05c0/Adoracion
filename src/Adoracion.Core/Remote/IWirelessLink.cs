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

using System.Collections.Generic;

namespace Adoracion.Core.Remote;

/// <summary>
/// Whether this computer is joined to a wireless network, and which private IPv4 addresses it has.
/// </summary>
public interface IWirelessLink
{
    /// <summary>
    /// Gets whether a wireless interface is joined to a network. Ethernet does not count.
    /// </summary>
    bool IsStationAssociated { get; }

    /// <summary>
    /// Gets whether a wired Ethernet interface is connected to a private network.
    /// </summary>
    bool IsEthernetConnected { get; }

    /// <summary>
    /// Gets the private IPv4 addresses. Loopback and public addresses are absent.
    /// </summary>
    IReadOnlyList<string> PrivateAddresses { get; }
}
