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

namespace Adoracion.Core.Remote;

/// <summary>
/// The result of starting an access point. A missing gateway is a failure.
/// </summary>
public sealed class WirelessStart
{
    private WirelessStart(bool started, string ssid, string passphrase, string? gateway, string? error)
    {
        Started = started;
        Ssid = ssid;
        Passphrase = passphrase;
        Gateway = gateway;
        Error = error;
    }

    /// <summary>Gets whether the access point is up and reported a gateway.</summary>
    public bool Started { get; }

    /// <summary>Gets the network name. Empty when <see cref="Started"/> is false.</summary>
    public string Ssid { get; }

    /// <summary>Gets the passphrase. Empty when <see cref="Started"/> is false. It is not logged.</summary>
    public string Passphrase { get; }

    /// <summary>Gets the gateway a phone uses after it joins. Null when the start failed.</summary>
    public string? Gateway { get; }

    /// <summary>Gets the failure reason. Null when <see cref="Started"/> is true.</summary>
    public string? Error { get; }

    /// <summary>
    /// Creates a start that came up with a gateway.
    /// </summary>
    /// <param name="ssid">The network name.</param>
    /// <param name="passphrase">The WPA2 passphrase.</param>
    /// <param name="gateway">The gateway address.</param>
    /// <returns>A started result, or a failure when the gateway is missing.</returns>
    public static WirelessStart Ready(string ssid, string passphrase, string? gateway)
    {
        if (string.IsNullOrWhiteSpace(ssid) || string.IsNullOrWhiteSpace(passphrase) || string.IsNullOrWhiteSpace(gateway))
            return Failed("The access point did not report a gateway.");

        return new WirelessStart(true, ssid, passphrase, gateway, null);
    }

    /// <summary>
    /// Creates a start that did not come up.
    /// </summary>
    /// <param name="error">The failure reason.</param>
    /// <returns>The failed result.</returns>
    public static WirelessStart Failed(string error) =>
        new(false, string.Empty, string.Empty, null, string.IsNullOrWhiteSpace(error) ? "The access point did not start." : error);
}

/// <summary>
/// A temporary access point used when this computer is not joined to Wi-Fi.
/// Linux uses NetworkManager. Windows uses the hosted network. macOS and Flatpak use an adapter that refuses.
/// </summary>
public interface IWirelessAccessPoint
{
    /// <summary>
    /// Starts the access point and returns its name, passphrase, and gateway.
    /// A failure or a missing gateway leaves it down and does not throw.
    /// </summary>
    /// <returns>The start result.</returns>
    WirelessStart Start();

    /// <summary>
    /// Brings the access point down. A second call does nothing.
    /// </summary>
    void Stop();
}
