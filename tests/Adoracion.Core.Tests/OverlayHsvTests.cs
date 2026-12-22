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

using Adoracion.App.ViewModels;

namespace Adoracion.Core.Tests;

/// <summary>
/// Hex colors round-trip through hue, saturation, and value.
/// </summary>
public class OverlayHsvTests
{
    /// <summary>
    /// Cyan, a short hex, and an alpha hex keep their RGB channels.
    /// </summary>
    [Theory]
    [InlineData("#00FFFF", "#00FFFF")]
    [InlineData("#0ff", "#00FFFF")]
    [InlineData("#8000FFFF", "#00FFFF")]
    [InlineData("00ffff", "#00FFFF")]
    public void Hex_round_trips_through_hsv(string input, string expected)
    {
        Assert.True(OverlayHsv.TryParseRgb(input, out var red, out var green, out var blue));
        OverlayHsv.RgbToHsv(red, green, blue, out var hue, out var saturation, out var value);
        OverlayHsv.HsvToRgb(hue, saturation, value, out var nextRed, out var nextGreen, out var nextBlue);
        Assert.Equal(expected, OverlayHsv.ToHex(nextRed, nextGreen, nextBlue));
    }

    /// <summary>
    /// A value that is not a color is refused.
    /// </summary>
    [Fact]
    public void Invalid_hex_is_refused()
    {
        Assert.False(OverlayHsv.TryParseRgb("nope", out _, out _, out _));
        Assert.Null(HexColor.Normalize("#12"));
        Assert.Equal("#112233", HexColor.Normalize("112233"));
    }
}
