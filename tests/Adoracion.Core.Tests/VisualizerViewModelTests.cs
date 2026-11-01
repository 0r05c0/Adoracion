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
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Visualizer levels from the fake playback port. No audio device is opened.
/// </summary>
public class VisualizerViewModelTests
{
    /// <summary>
    /// Silence stays inactive, a raised level is active, and stop clears the bars.
    /// </summary>
    [Fact]
    public void Levels_are_silent_then_active_and_stop_resets_them()
    {
        var playback = new FakePlaybackService();
        var visualizer = new VisualizerViewModel(playback);

        Assert.False(visualizer.IsActive);
        Assert.Empty(visualizer.Levels);

        playback.SetVisualizerLevels([0d, 0d]);
        Assert.False(visualizer.IsActive);

        playback.SetVisualizerLevels([0.2, 0.8]);
        Assert.True(visualizer.IsActive);
        Assert.Equal([0.2, 0.8], visualizer.Levels);

        playback.Stop();
        Assert.False(visualizer.IsActive);
        Assert.Empty(visualizer.Levels);
    }
}
