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
/// Reports the local name without advertising. Tests use this when they omit a fake.
/// </summary>
public sealed class NullRemoteMdns : IRemoteMdns
{
    /// <inheritdoc />
    public string HostName => RemoteMdnsNames.HostName;

    /// <inheritdoc />
    public bool TryStart(int port) => true;

    /// <inheritdoc />
    public void Stop()
    {
    }
}
