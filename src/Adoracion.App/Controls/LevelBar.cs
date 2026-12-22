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

using Avalonia;
using Avalonia.Controls;

namespace Adoracion.App.Controls;

/// <summary>
/// One transport bar. <see cref="Scale"/> is a fraction of the theme height, drawn from the vertical center.
/// </summary>
public class LevelBar : Decorator
{
    /// <summary>Gets the scale, from 0 to 1.</summary>
    public static readonly StyledProperty<double> ScaleProperty =
        AvaloniaProperty.Register<LevelBar, double>(nameof(Scale), 5d / 35d);

    static LevelBar()
    {
        AffectsArrange<LevelBar>(ScaleProperty);
    }

    /// <summary>
    /// Creates a bar that clips its fill to the arranged slot.
    /// </summary>
    public LevelBar()
    {
        ClipToBounds = true;
    }

    /// <summary>Gets or sets the fraction of the bar height that is filled.</summary>
    public double Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var child = Child;
        if (child is null)
            return finalSize;

        var scale = Scale;
        if (double.IsNaN(scale) || scale < 0)
            scale = 0;
        else if (scale > 1)
            scale = 1;

        var height = finalSize.Height * scale;
        var y = (finalSize.Height - height) / 2;
        child.Arrange(new Rect(0, y, finalSize.Width, height));
        return finalSize;
    }
}
