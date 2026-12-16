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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Avalonia.Input;

namespace Adoracion.UITests;

/// <summary>
/// The audience window shows the image control or the video surface, not both.
/// </summary>
public class AudienceWindowTests
{
    /// <summary>
    /// The audience window paints the picture. It does not host visualizer bars.
    /// </summary>
    [AvaloniaFact]
    public void Audience_window_does_not_show_visualizer_bars()
    {
        var window = new MediaWindow { DataContext = new AudienceViewModel() };
        window.Show();
        Assert.Null(window.FindControl<Control>("VisualizerHost"));
        window.Shutdown();
    }

    /// <summary>
    /// The image control is visible only while an image is showing. The surface is visible only for video.
    /// </summary>
    [AvaloniaFact]
    public void Image_and_video_controls_follow_the_state()
    {
        var image = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(image, [0x89, 0x50, 0x4E, 0x47]);
        try
        {
            var audience = new AudienceViewModel();
            var window = new MediaWindow { DataContext = audience };
            window.Show();

            audience.Show(image);
            Assert.True(window.FindControl<Control>("ImgViewer")!.IsVisible);
            Assert.False(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);

            audience.Show("sermon.mp4");
            Assert.False(window.FindControl<Control>("ImgViewer")!.IsVisible);
            Assert.True(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);
            window.Shutdown();
        }
        finally
        {
            File.Delete(image);
        }
    }

    /// <summary>
    /// A video that starts through the playback port, not through the open-file command, shows on the audience surface.
    /// </summary>
    [AvaloniaFact]
    public async Task A_video_started_through_the_port_shows_on_the_audience_surface()
    {
        var playback = new AnnouncingPlayback();
        var window = new MediaWindow { DataContext = new AudienceViewModel(playback) };
        window.Show();
        Assert.False(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);

        await playback.PlayAsync("sermon.mp4");
        window.VideoSurface!.Present(new VideoFrame(8, 8, 32, new byte[8 * 32]));

        Assert.True(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);
        Assert.Equal(8, window.VideoSurface.FrameWidth);
        window.Shutdown();
    }

    /// <summary>
    /// A full screen audience window has a close button that shows on mouse move. It hides the window, and the next play brings it back.
    /// </summary>
    [AvaloniaFact]
    public async Task The_close_button_hides_the_window_and_playback_brings_it_back()
    {
        var playback = new AnnouncingPlayback();
        var scheduler = new HeldScheduler();
        var window = new MediaWindow { DataContext = new AudienceViewModel(playback), WindowState = WindowState.FullScreen };
        var overlay = new AudienceOverlayViewModel(playback, AudienceAppearance.Read(new MemorySettings()), scheduler, _ => false);
        window.AttachOverlay(overlay);
        window.Show();

        var close = window.FindControl<Button>("OverlayClose")!;
        Assert.False(close.IsVisible);

        overlay.MouseMove();
        Assert.True(close.IsVisible);

        close.Command!.Execute(null);
        Assert.False(window.IsVisible);

        await playback.PlayAsync("sermon.mp4");
        Assert.True(window.IsVisible);
        window.Shutdown();
    }

    private sealed class HeldScheduler : IUiScheduler
    {
        public void Post(Action action)
        {
        }
    }

    private sealed class MemorySettings : ISettingsStore
    {
        public event EventHandler<SettingChangedEventArgs>? SettingChanged
        {
            add { }
            remove { }
        }

        public string GetSetting(string key, string defaultValue = "") => defaultValue;

        public void SetSetting(string key, string value)
        {
        }
    }

    private sealed class AnnouncingPlayback : IPlaybackService
    {
        public bool IsPlaying => false;

        public event EventHandler? PlaybackStateChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<string?>? NowPlayingChanged;

        public Task PlayAsync(string filePath, CancellationToken token = default)
        {
            NowPlayingChanged?.Invoke(this, filePath);
            return Task.CompletedTask;
        }

        public void TogglePlayPause()
        {
        }

        public void Stop() => NowPlayingChanged?.Invoke(this, null);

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
}
