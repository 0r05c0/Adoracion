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

namespace Adoracion.Core.Displays;

/// <summary>
/// One display. Coordinates are Avalonia pixels. Names are trusted only after screen details are requested.
/// </summary>
public sealed class DisplayScreen
{
    /// <summary>
    /// Creates a display record.
    /// </summary>
    /// <param name="id">The screen id.</param>
    /// <param name="x">The left edge of the full bounds.</param>
    /// <param name="y">The top edge of the full bounds.</param>
    /// <param name="width">The full bounds width.</param>
    /// <param name="height">The full bounds height.</param>
    /// <param name="workX">The left edge of the work area.</param>
    /// <param name="workY">The top edge of the work area.</param>
    /// <param name="workWidth">The work area width.</param>
    /// <param name="workHeight">The work area height.</param>
    /// <param name="isPrimary">True for the primary display.</param>
    /// <param name="scale">The display scale.</param>
    public DisplayScreen(
        string id,
        int x,
        int y,
        int width,
        int height,
        int workX,
        int workY,
        int workWidth,
        int workHeight,
        bool isPrimary,
        double scale)
    {
        Id = id;
        X = x;
        Y = y;
        Width = width;
        Height = height;
        WorkX = workX;
        WorkY = workY;
        WorkWidth = workWidth;
        WorkHeight = workHeight;
        IsPrimary = isPrimary;
        Scale = scale;
    }

    /// <inheritdoc />
    public override string ToString() => Id + (IsPrimary ? " (Primary)" : " (Secondary)");

    /// <summary>Gets the screen id.</summary>
    public string Id { get; }

    /// <summary>Gets the left edge of the full bounds.</summary>
    public int X { get; }

    /// <summary>Gets the top edge of the full bounds.</summary>
    public int Y { get; }

    /// <summary>Gets the full bounds width.</summary>
    public int Width { get; }

    /// <summary>Gets the full bounds height.</summary>
    public int Height { get; }

    /// <summary>Gets the left edge of the work area.</summary>
    public int WorkX { get; }

    /// <summary>Gets the top edge of the work area.</summary>
    public int WorkY { get; }

    /// <summary>Gets the work area width.</summary>
    public int WorkWidth { get; }

    /// <summary>Gets the work area height.</summary>
    public int WorkHeight { get; }

    /// <summary>Gets a value indicating whether this is the primary display.</summary>
    public bool IsPrimary { get; }

    /// <summary>Gets the display scale.</summary>
    public double Scale { get; }
}
