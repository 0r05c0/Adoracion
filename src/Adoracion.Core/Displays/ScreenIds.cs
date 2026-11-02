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
using System.Linq;

namespace Adoracion.Core.Displays;

/// <summary>
/// Gives every display its own id, even when the platform reports the same name twice.
/// </summary>
public static class ScreenIds
{
    /// <summary>
    /// Appends the screen position to every name that appears more than once.
    /// </summary>
    /// <param name="names">The platform names in screen order.</param>
    /// <returns>Ids that are all different.</returns>
    public static IReadOnlyList<string> Unique(IReadOnlyList<string> names)
    {
        var counts = names.GroupBy(name => name).ToDictionary(group => group.Key, group => group.Count());
        return names.Select((name, index) => counts[name] > 1 ? name + "-" + index : name).ToList();
    }
}
