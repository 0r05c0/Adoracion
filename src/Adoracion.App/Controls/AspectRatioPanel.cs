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
using Avalonia;
using Avalonia.Controls;

namespace Adoracion.App.Controls;

/// <summary>
/// Sizes its child to <see cref="Ratio"/>, using the available width when that width is known.
/// </summary>
public class AspectRatioPanel : Decorator
{
    /// <summary>Gets the width divided by the height.</summary>
    public static readonly StyledProperty<double> RatioProperty =
        AvaloniaProperty.Register<AspectRatioPanel, double>(nameof(Ratio), 16d / 9d);

    static AspectRatioPanel()
    {
        AffectsMeasure<AspectRatioPanel>(RatioProperty);
    }

    /// <summary>Gets or sets the width divided by the height.</summary>
    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var ratio = Ratio > 0 ? Ratio : 16d / 9d;
        var width = availableSize.Width;
        var height = availableSize.Height;

        if (double.IsInfinity(width) && double.IsInfinity(height))
        {
            Child?.Measure(availableSize);
            return Child?.DesiredSize ?? default;
        }

        if (double.IsInfinity(width))
            width = height * ratio;
        else
            height = width / ratio;

        if (!double.IsInfinity(availableSize.Height) && height > availableSize.Height)
        {
            height = availableSize.Height;
            width = height * ratio;
        }

        if (!double.IsInfinity(availableSize.Width) && width > availableSize.Width)
        {
            width = availableSize.Width;
            height = width / ratio;
        }

        var constraint = new Size(Math.Max(0, width), Math.Max(0, height));
        Child?.Measure(constraint);
        return constraint;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
