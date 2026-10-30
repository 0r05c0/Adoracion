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
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Scheduling;

namespace Adoracion.UITests;

/// <summary>
/// The operator window has a library, a playlist, and transport.
/// </summary>
public class OperatorShellTests
{
    /// <summary>
    /// The three regions exist and the play button uses the transport command.
    /// </summary>
    [AvaloniaFact]
    public void Regions_exist_and_play_is_bound()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock());
        var window = new MainWindow { DataContext = viewModel };
        window.Show();

        Assert.NotNull(window.FindControl<Control>("LibraryRegion"));
        Assert.NotNull(window.FindControl<Control>("PlaylistRegion"));
        Assert.NotNull(window.FindControl<Control>("TransportRegion"));
        Assert.NotNull(window.Preview);

        var play = window.FindControl<Button>("PlayButton");
        Assert.NotNull(play);
        Assert.Same(viewModel.TogglePlayPauseCommand, play.Command);
        window.Close();
    }

    private sealed class IdlePlayback : IPlaybackService
    {
        public bool IsPlaying => false;

        public event EventHandler? PlaybackStateChanged
        {
            add { }
            remove { }
        }

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
        }

        public void Stop()
        {
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => 0;

        public void SetTime(long time)
        {
        }

        public long GetDuration() => 0;

        public void Dispose()
        {
        }
    }

    private sealed class IdlePicker : Adoracion.App.Services.IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(Action tick)
        {
        }

        public void Stop()
        {
        }
    }
}
