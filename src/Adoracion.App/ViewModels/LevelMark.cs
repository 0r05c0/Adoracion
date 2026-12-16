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

using System.ComponentModel;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One transport bar. The list stays put, and <see cref="Scale"/> changes with the playback levels.
/// </summary>
public sealed class LevelMark : INotifyPropertyChanged
{
    private double _scale;

    /// <summary>
    /// Creates a bar at <paramref name="scale"/>.
    /// </summary>
    /// <param name="scale">The fraction of the theme height, from the short rest up to 1.</param>
    public LevelMark(double scale) => _scale = scale;

    /// <summary>Gets or sets the fraction of the theme height.</summary>
    public double Scale
    {
        get => _scale;
        set
        {
            if (_scale == value)
                return;

            _scale = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Scale)));
        }
    }

    /// <summary>Occurs when <see cref="Scale"/> changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;
}
