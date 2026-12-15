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
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Audience bars for the playback port. It does not read an engine audio callback.
/// </summary>
public partial class VisualizerViewModel : ObservableObject
{
    /// <summary>Gets the bar height, in device pixels, for a full level.</summary>
    public const double FullHeight = 64;

    private readonly IPlaybackService _playback;
    private readonly IUiScheduler _scheduler;

    /// <summary>
    /// Creates the visualizer and reads the current levels.
    /// </summary>
    /// <param name="playback">The playback port. Tests pass a fake.</param>
    /// <param name="scheduler">Posts level updates onto the operator thread. Tests omit it.</param>
    public VisualizerViewModel(IPlaybackService playback, IUiScheduler? scheduler = null)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _scheduler = scheduler ?? new ImmediateScheduler();
        _playback.VisualizerChanged += (_, _) => _scheduler.Post(Pull);
        Pull();
    }

    /// <summary>Gets the levels from 0 to 1. An empty port reads as silence.</summary>
    public IReadOnlyList<double> Levels { get; private set; } = [];

    /// <summary>Gets the bar heights for the view.</summary>
    public IReadOnlyList<double> Bars { get; private set; } = [];

    /// <summary>Gets whether any bar is above silence.</summary>
    public bool IsActive { get; private set; }

    private void Pull()
    {
        var levels = _playback.VisualizerLevels ?? [];
        Levels = levels.ToArray();
        Bars = Levels.Select(level => Math.Clamp(level, 0, 1) * FullHeight).ToArray();
        IsActive = Levels.Any(level => level > 0);
        OnPropertyChanged(nameof(Levels));
        OnPropertyChanged(nameof(Bars));
        OnPropertyChanged(nameof(IsActive));
    }
}
