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
/// Names used when the phone remote advertises over mDNS.
/// </summary>
public static class RemoteMdnsNames
{
    /// <summary>Gets the host label without the <c>.local</c> suffix.</summary>
    public const string HostLabel = "adoracion-remote";

    /// <summary>Gets the name phones open, for example <c>adoracion-remote.local</c>.</summary>
    public const string HostName = HostLabel + ".local";
}

/// <summary>
/// Advertises the phone remote as a local host name so phones can open <see cref="RemoteMdnsNames.HostName"/> instead of an IP.
/// Failures do not throw. Haukcode.Mdns types stay inside the App adapter.
/// </summary>
public interface IRemoteMdns
{
    /// <summary>Gets the name phones open, for example <c>adoracion-remote.local</c>.</summary>
    string HostName { get; }

    /// <summary>
    /// Starts advertising <see cref="HostName"/> for the listen port.
    /// A second call replaces the previous advertisement. Failures return false and leave advertising off.
    /// </summary>
    /// <param name="port">The HTTP listen port.</param>
    /// <returns>Whether advertising started.</returns>
    bool TryStart(int port);

    /// <summary>
    /// Stops advertising. A second call does nothing.
    /// </summary>
    void Stop();
}
