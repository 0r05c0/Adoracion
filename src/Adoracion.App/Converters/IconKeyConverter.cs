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
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Adoracion.App.Converters;

/// <summary>
/// Turns an icon resource key into the geometry stored under that key.
/// </summary>
public sealed class IconKeyConverter : IValueConverter
{
    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string key || key.Length == 0 || Avalonia.Application.Current is not { } app)
            return null;

        return app.TryGetResource(key, null, out var found) && found is Geometry geometry
            ? geometry
            : null;
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
