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
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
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

        var names = window.GetVisualDescendants().OfType<Control>().Select(control => control.Name).ToArray();
        Assert.Contains("PART_LibrarySlot", names);
        Assert.Contains("PART_PlaylistSlot", names);
        Assert.Contains("PART_TransportSlot", names);
        Assert.NotNull(window.Preview);

        var play = window.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_PlayPause");
        Assert.Same(viewModel.TogglePlayPauseCommand, play.Command);
        window.Close();
    }

    /// <summary>
    /// A full-size frame stays inside the small preview. The picture belongs on the audience window.
    /// </summary>
    [AvaloniaFact]
    public void A_large_frame_stays_in_the_small_preview()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock());
        var window = new MainWindow { DataContext = viewModel, Width = 900, Height = 600 };
        window.Show();

        var preview = window.Preview!;
        preview.Present(new Adoracion.Core.Media.VideoFrame(1280, 720, 1280 * 4, new byte[1280 * 720 * 4]));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(preview.Bounds.Width <= 100, $"preview width {preview.Bounds.Width}");
        Assert.True(preview.Bounds.Height <= 56, $"preview height {preview.Bounds.Height}");
        window.Close();
    }

    /// <summary>
    /// An idle player keeps the seek thumb at the start, not at the end of an empty range.
    /// </summary>
    [AvaloniaFact]
    public void Idle_seek_thumb_rests_at_the_start()
    {
        var player = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock());
        var window = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        window.Show();

        var seek = window.GetVisualDescendants().OfType<Slider>().First(slider => slider.Name == "PART_Seek");
        seek.UpdateLayout();

        Assert.Equal(0, seek.GetVisualDescendants().OfType<Thumb>().Single().Bounds.X);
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
