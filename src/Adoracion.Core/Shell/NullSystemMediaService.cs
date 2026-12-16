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

namespace Adoracion.Core.Shell;

/// <summary>
/// Accepts session updates and never reports a command. macOS registers this service.
/// </summary>
public sealed class NullSystemMediaService : ISystemMediaService
{
    /// <inheritdoc />
    public void Publish(SystemMediaSnapshot snapshot)
    {
    }

    /// <inheritdoc />
    public void Clear()
    {
    }

    /// <inheritdoc />
    public event EventHandler<SystemMediaCommand>? CommandRequested
    {
        add { }
        remove { }
    }
}
