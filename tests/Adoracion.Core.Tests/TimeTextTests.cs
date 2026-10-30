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

using Adoracion.Core;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks transport time text.
/// </summary>
public class TimeTextTests
{
    /// <summary>
    /// Positions under an hour use minutes and seconds. An hour or more adds hours.
    /// </summary>
    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(59_000, "00:59")]
    [InlineData(61_000, "01:01")]
    [InlineData(3_600_000, "01:00:00")]
    [InlineData(-1, "00:00")]
    public void Formats_transport_time(long milliseconds, string expected)
    {
        Assert.Equal(expected, TimeText.Format(milliseconds));
    }
}
