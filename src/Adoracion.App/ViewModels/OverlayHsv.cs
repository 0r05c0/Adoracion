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
using System.Globalization;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Converts between a stored hex color and hue, saturation, and value.
/// </summary>
public static class OverlayHsv
{
    /// <summary>
    /// Reads a #RGB, #RRGGBB, or #AARRGGBB color. Alpha is ignored.
    /// </summary>
    /// <param name="hex">The color text.</param>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <returns>True when <paramref name="hex"/> is a stored color.</returns>
    public static bool TryParseRgb(string? hex, out byte red, out byte green, out byte blue)
    {
        red = 0;
        green = 0;
        blue = 0;
        var normalized = HexColor.Normalize(hex);
        if (normalized is null)
            return false;

        if (normalized.Length == 4)
        {
            red = Repeat(normalized[1]);
            green = Repeat(normalized[2]);
            blue = Repeat(normalized[3]);
            return true;
        }

        var start = normalized.Length == 9 ? 3 : 1;
        red = ByteAt(normalized, start);
        green = ByteAt(normalized, start + 2);
        blue = ByteAt(normalized, start + 4);
        return true;
    }

    /// <summary>
    /// Writes the channels as #RRGGBB.
    /// </summary>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <returns>An uppercase hex color.</returns>
    public static string ToHex(byte red, byte green, byte blue) =>
        string.Create(CultureInfo.InvariantCulture, $"#{red:X2}{green:X2}{blue:X2}");

    /// <summary>
    /// Converts RGB channels to hue, saturation, and value.
    /// </summary>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <param name="hue">Hue from 0 to 360.</param>
    /// <param name="saturation">Saturation from 0 to 1.</param>
    /// <param name="value">Value from 0 to 1.</param>
    public static void RgbToHsv(byte red, byte green, byte blue, out double hue, out double saturation, out double value)
    {
        var r = red / 255d;
        var g = green / 255d;
        var b = blue / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        value = max;
        saturation = max <= 0 ? 0 : delta / max;
        if (delta <= 0)
        {
            hue = 0;
            return;
        }

        if (max == r)
            hue = 60 * (((g - b) / delta) % 6);
        else if (max == g)
            hue = 60 * (((b - r) / delta) + 2);
        else
            hue = 60 * (((r - g) / delta) + 4);

        if (hue < 0)
            hue += 360;
    }

    /// <summary>
    /// Converts hue, saturation, and value to RGB channels.
    /// </summary>
    /// <param name="hue">Hue from 0 to 360.</param>
    /// <param name="saturation">Saturation from 0 to 1.</param>
    /// <param name="value">Value from 0 to 1.</param>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    public static void HsvToRgb(double hue, double saturation, double value, out byte red, out byte green, out byte blue)
    {
        hue = ((hue % 360) + 360) % 360;
        saturation = Clamp01(saturation);
        value = Clamp01(value);

        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs((hue / 60d % 2) - 1));
        var match = value - chroma;
        double r;
        double g;
        double b;

        if (hue < 60)
            (r, g, b) = (chroma, x, 0);
        else if (hue < 120)
            (r, g, b) = (x, chroma, 0);
        else if (hue < 180)
            (r, g, b) = (0, chroma, x);
        else if (hue < 240)
            (r, g, b) = (0, x, chroma);
        else if (hue < 300)
            (r, g, b) = (x, 0, chroma);
        else
            (r, g, b) = (chroma, 0, x);

        red = Channel(r + match);
        green = Channel(g + match);
        blue = Channel(b + match);
    }

    private static byte Repeat(char digit)
    {
        var nibble = HexNibble(digit);
        return (byte)((nibble << 4) | nibble);
    }

    private static byte ByteAt(string text, int index) =>
        (byte)((HexNibble(text[index]) << 4) | HexNibble(text[index + 1]));

    private static int HexNibble(char digit)
    {
        if (digit is >= '0' and <= '9')
            return digit - '0';
        if (digit is >= 'a' and <= 'f')
            return digit - 'a' + 10;
        return digit - 'A' + 10;
    }

    private static double Clamp01(double value)
    {
        if (value < 0)
            return 0;
        if (value > 1)
            return 1;
        return value;
    }

    private static byte Channel(double value)
    {
        var scaled = (int)Math.Round(value * 255d);
        if (scaled < 0)
            return 0;
        if (scaled > 255)
            return 255;
        return (byte)scaled;
    }
}
