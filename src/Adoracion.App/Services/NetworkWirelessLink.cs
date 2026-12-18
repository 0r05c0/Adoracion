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
using System.Runtime.InteropServices;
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
                if (WindowsStationConnected())
                    return true;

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
    public bool IsEthernetConnected
    {
        get
        {
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || !IsEthernet(nic))
                        continue;

                    foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                    {
                        var address = unicast.Address;
                        if (address.AddressFamily == AddressFamily.InterNetwork && RemoteCode.IsPrivate(address))
                            return true;
                    }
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

    private static bool IsEthernet(NetworkInterface nic)
    {
        if (IsWireless(nic))
            return false;

        if (nic.NetworkInterfaceType is not (
            NetworkInterfaceType.Ethernet
            or NetworkInterfaceType.GigabitEthernet
            or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx
            or NetworkInterfaceType.Ethernet3Megabit))
            return false;

        var name = nic.Name ?? string.Empty;
        if (name.StartsWith("docker", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("br-", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("veth", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("virbr", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("tun", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("tap", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wg", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("tailscale", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zt", StringComparison.OrdinalIgnoreCase))
            return false;

        var description = nic.Description ?? string.Empty;
        if (description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
            || description.Contains("VMware", StringComparison.OrdinalIgnoreCase)
            || description.Contains("WSL", StringComparison.OrdinalIgnoreCase)
            || description.Contains("TAP-", StringComparison.OrdinalIgnoreCase)
            || description.Contains("WireGuard", StringComparison.OrdinalIgnoreCase)
            || description.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Tailscale", StringComparison.OrdinalIgnoreCase)
            || description.Contains("VPN", StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    private static bool IsWireless(NetworkInterface nic)
    {
        if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            return true;

        // Linux often reports a station as Ethernet. The kernel name still starts with wl.
        var name = nic.Name;
        if (name.StartsWith("wlan", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wlp", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wlx", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wifi", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!OperatingSystem.IsWindows())
            return false;

        var description = nic.Description ?? string.Empty;
        if (description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase))
            return false;

        return description.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase)
            || description.Contains("WiFi", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Wireless", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase)
            || name.Contains("WiFi", StringComparison.OrdinalIgnoreCase);
    }

    private static bool WindowsStationConnected()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        var handle = IntPtr.Zero;
        var list = IntPtr.Zero;
        try
        {
            if (Native.WlanOpenHandle(2, IntPtr.Zero, out _, out handle) != 0 || handle == IntPtr.Zero)
                return false;

            if (Native.WlanEnumInterfaces(handle, IntPtr.Zero, out list) != 0 || list == IntPtr.Zero)
                return false;

            var count = Marshal.ReadInt32(list);
            if (count is < 1 or > 16)
                return false;

            var stride = Marshal.SizeOf<WlanInterfaceInfo>();
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WlanInterfaceInfo>(IntPtr.Add(list, 8 + (i * stride)));
                if (info.State == 1)
                    return true;
            }
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (list != IntPtr.Zero)
                Native.WlanFreeMemory(list);
            if (handle != IntPtr.Zero)
                Native.WlanCloseHandle(handle, IntPtr.Zero);
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanInterfaceInfo
    {
        public Guid InterfaceGuid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Description;

        public int State;
    }

    private static class Native
    {
        [DllImport("wlanapi.dll")]
        public static extern int WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

        [DllImport("wlanapi.dll")]
        public static extern int WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

        [DllImport("wlanapi.dll")]
        public static extern void WlanFreeMemory(IntPtr memory);
    }
}
