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
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Reads station association and private IPv4 addresses from the operating system.
/// Network interface types stay in this adapter.
/// </summary>
public sealed class NetworkWirelessLink : IWirelessLink
{
    /// <inheritdoc />
    public bool IsStationAssociated
    {
        get
        {
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus == OperationalStatus.Up && IsWireless(nic))
                        return true;
                }
            }
            catch (NetworkInformationException)
            {
                return false;
            }

            return false;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> PrivateAddresses
    {
        get
        {
            var addresses = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up)
                        continue;

                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                    {
                        var address = unicast.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork || !RemoteCode.IsPrivate(address))
                            continue;

                        var text = address.ToString();
                        if (!addresses.Contains(text))
                            addresses.Add(text);
                    }
                }
            }
            catch (NetworkInformationException)
            {
                return Array.Empty<string>();
            }

            return addresses;
        }
    }

    private static bool IsWireless(NetworkInterface nic)
    {
        if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            return true;

        // Linux often reports a station as Ethernet. The kernel name still starts with wl.
        var name = nic.Name;
        return name.StartsWith("wlan", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wlp", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wlx", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wifi", StringComparison.OrdinalIgnoreCase);
    }
}
