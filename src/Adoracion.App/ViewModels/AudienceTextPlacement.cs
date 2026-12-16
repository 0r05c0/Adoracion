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

namespace Adoracion.App.ViewModels;

/// <summary>
/// Where the audience sentence sits. Corner and edge cells keep a one percent margin, matching v1.
/// </summary>
public sealed class AudienceTextPlacement
{
    private AudienceTextPlacement(
        string horizontal,
        string vertical,
        string textAlign,
        double left,
        double top,
        double right,
        double bottom)
    {
        Horizontal = horizontal;
        Vertical = vertical;
        TextAlign = textAlign;
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>Gets Left, Center, or Right.</summary>
    public string Horizontal { get; }

    /// <summary>Gets Top, Center, or Bottom.</summary>
    public string Vertical { get; }

    /// <summary>Gets Left, Center, or Right for the lines inside the block.</summary>
    public string TextAlign { get; }

    /// <summary>Gets the left margin.</summary>
    public double Left { get; }

    /// <summary>Gets the top margin.</summary>
    public double Top { get; }

    /// <summary>Gets the right margin.</summary>
    public double Right { get; }

    /// <summary>Gets the bottom margin.</summary>
    public double Bottom { get; }

    /// <summary>
    /// Places <paramref name="position"/> inside a frame of <paramref name="width"/> by <paramref name="height"/>.
    /// An unknown name stays centered, as the v1 switch did.
    /// </summary>
    /// <param name="position">One of the nine overlay positions.</param>
    /// <param name="width">The frame width. A missing size uses no margin.</param>
    /// <param name="height">The frame height. A missing size uses no margin.</param>
    /// <returns>The alignment and margin.</returns>
    public static AudienceTextPlacement For(string? position, double width, double height)
    {
        var across = width > 0 ? width * 0.01 : 0;
        var down = height > 0 ? height * 0.01 : 0;
        return position switch
        {
            "TopLeft" => new AudienceTextPlacement("Left", "Top", "Left", across, down, 0, 0),
            "TopCenter" => new AudienceTextPlacement("Center", "Top", "Center", 0, down, 0, 0),
            "TopRight" => new AudienceTextPlacement("Right", "Top", "Right", 0, down, across, 0),
            "CenterLeft" => new AudienceTextPlacement("Left", "Center", "Left", across, 0, 0, 0),
            "Center" => new AudienceTextPlacement("Center", "Center", "Center", 0, 0, 0, 0),
            "CenterRight" => new AudienceTextPlacement("Right", "Center", "Right", 0, 0, across, 0),
            "BottomLeft" => new AudienceTextPlacement("Left", "Bottom", "Left", across, 0, 0, down),
            "BottomCenter" => new AudienceTextPlacement("Center", "Bottom", "Center", 0, 0, 0, down),
            "BottomRight" => new AudienceTextPlacement("Right", "Bottom", "Right", 0, 0, across, down),
            _ => new AudienceTextPlacement("Center", "Center", "Center", 0, 0, 0, 0)
        };
    }
}
