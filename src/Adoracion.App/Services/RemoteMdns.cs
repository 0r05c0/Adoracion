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
using Adoracion.Core.Remote;
using Haukcode.Mdns;

namespace Adoracion.App.Services;

/// <summary>
/// Advertises the phone remote with Haukcode.Mdns so phones can resolve <see cref="RemoteMdnsNames.HostName"/>.
/// </summary>
public sealed class RemoteMdns : IRemoteMdns, IDisposable
{
    private MdnsAdvertiser? _advertiser;

    /// <inheritdoc />
    public string HostName => RemoteMdnsNames.HostName;

    /// <inheritdoc />
    public bool TryStart(int port)
    {
        Stop();
        if (port is < 1 or > 65535)
            return false;

        try
        {
            var profile = new ServiceProfile(
                "Adoracion Remote",
                "_http._tcp",
                (ushort)port,
                hostname: RemoteMdnsNames.HostLabel);
            _advertiser = new MdnsAdvertiser(profile);
            _advertiser.Start();
            return true;
        }
        catch (Exception)
        {
            Stop();
            return false;
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        var advertiser = _advertiser;
        _advertiser = null;
        if (advertiser is null)
            return;

        try
        {
            advertiser.Dispose();
        }
        catch (Exception)
        {
            // An advertiser that is already closed stays closed.
        }
    }

    /// <inheritdoc />
    public void Dispose() => Stop();
}
