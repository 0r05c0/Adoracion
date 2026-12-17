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
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Starts a Windows hosted network through wlanapi. A failure sets no gateway and does not throw.
/// There is no Windows target framework and no WinRT type in this adapter.
/// </summary>
public sealed class WindowsWirelessAccessPoint : IWirelessAccessPoint
{
    private const uint EnableOpcode = 3;
    private const uint ConnectionOpcode = 0;

    // The hosted-network adapter uses this address when Windows does not publish another.
    private const string HostedGateway = "192.168.173.1";

    private readonly object _gate = new();
    private IntPtr _handle;

    /// <inheritdoc />
    public WirelessStart Start()
    {
        if (!OperatingSystem.IsWindows())
            return WirelessStart.Failed("The access point is not available on this system.");

        try
        {
            Stop();
            var ssid = RemoteCode.Ssid();
            var passphrase = RemoteCode.Passphrase();
            var handle = Open();
            if (handle == IntPtr.Zero)
                return WirelessStart.Failed("The access point did not start.");

            try
            {
                if (!Enable(handle) || !SetSsid(handle, ssid) || !SetKey(handle, passphrase) || !StartUsing(handle))
                {
                    ForceStop(handle);
                    Native.WlanCloseHandle(handle, IntPtr.Zero);
                    return WirelessStart.Failed("The access point did not start.");
                }
            }
            catch (Exception)
            {
                ForceStop(handle);
                Native.WlanCloseHandle(handle, IntPtr.Zero);
                return WirelessStart.Failed("The access point did not start.");
            }

            lock (_gate)
                _handle = handle;

            return WirelessStart.Ready(ssid, passphrase, Gateway());
        }
        catch (Exception)
        {
            Stop();
            return WirelessStart.Failed("The access point did not start.");
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        IntPtr handle;
        lock (_gate)
        {
            handle = _handle;
            _handle = IntPtr.Zero;
        }

        if (handle == IntPtr.Zero)
            return;

        try
        {
            ForceStop(handle);
            Native.WlanCloseHandle(handle, IntPtr.Zero);
        }
        catch (Exception)
        {
            // The hosted network is already down. Playback continues.
        }
    }

    private static IntPtr Open()
    {
        var opened = Native.WlanOpenHandle(2, IntPtr.Zero, out _, out var handle);
        return opened == 0 ? handle : IntPtr.Zero;
    }

    private static bool Enable(IntPtr handle)
    {
        var data = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(data, 1);
            return Native.WlanHostedNetworkSetProperty(handle, EnableOpcode, 4, data, out _, IntPtr.Zero) == 0
                && Native.WlanHostedNetworkInitSettings(handle, out _, IntPtr.Zero) == 0;
        }
        finally
        {
            Marshal.FreeHGlobal(data);
        }
    }

    private static bool SetSsid(IntPtr handle, string ssid)
    {
        var bytes = Encoding.UTF8.GetBytes(ssid);
        if (bytes.Length is 0 or > 32)
            return false;

        // DOT11_SSID is a 4-byte length and 32 name bytes. The peer count follows it.
        var data = Marshal.AllocHGlobal(40);
        try
        {
            for (var i = 0; i < 40; i++)
                Marshal.WriteByte(data, i, 0);

            Marshal.WriteInt32(data, bytes.Length);
            for (var i = 0; i < bytes.Length; i++)
                Marshal.WriteByte(data, 4 + i, bytes[i]);

            Marshal.WriteInt32(data, 36, 16);
            return Native.WlanHostedNetworkSetProperty(handle, ConnectionOpcode, 40, data, out _, IntPtr.Zero) == 0;
        }
        finally
        {
            Marshal.FreeHGlobal(data);
        }
    }

    private static bool SetKey(IntPtr handle, string passphrase)
    {
        var key = Encoding.UTF8.GetBytes(passphrase);
        return Native.WlanHostedNetworkSetSecondaryKey(handle, (uint)key.Length, key, true, false, out _, IntPtr.Zero) == 0;
    }

    private static bool StartUsing(IntPtr handle) =>
        Native.WlanHostedNetworkStartUsing(handle, out _, IntPtr.Zero) == 0;

    private static void ForceStop(IntPtr handle)
    {
        try
        {
            Native.WlanHostedNetworkForceStop(handle, out _, IntPtr.Zero);
        }
        catch (Exception)
        {
            // Stopping a network that never started is the failure path.
        }
    }

    private static string Gateway()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                var description = nic.Description;
                if (description.IndexOf("Hosted", StringComparison.OrdinalIgnoreCase) < 0
                    && description.IndexOf("Direct", StringComparison.OrdinalIgnoreCase) < 0
                    && description.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    var address = unicast.Address;
                    if (address.AddressFamily == AddressFamily.InterNetwork && RemoteCode.IsPrivate(address))
                        return address.ToString();
                }
            }
        }
        catch (NetworkInformationException)
        {
            return HostedGateway;
        }

        return HostedGateway;
    }

    private static class Native
    {
        [DllImport("wlanapi.dll")]
        public static extern int WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

        [DllImport("wlanapi.dll")]
        public static extern int WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanHostedNetworkSetProperty(
            IntPtr clientHandle,
            uint opCode,
            uint dataSize,
            IntPtr data,
            out int failReason,
            IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanHostedNetworkInitSettings(IntPtr clientHandle, out int failReason, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanHostedNetworkSetSecondaryKey(
            IntPtr clientHandle,
            uint keyLength,
            byte[] keyData,
            [MarshalAs(UnmanagedType.Bool)] bool isPassPhrase,
            [MarshalAs(UnmanagedType.Bool)] bool persistent,
            out int failReason,
            IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanHostedNetworkStartUsing(IntPtr clientHandle, out int failReason, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern int WlanHostedNetworkForceStop(IntPtr clientHandle, out int failReason, IntPtr reserved);
    }
}
