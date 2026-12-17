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
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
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
    /// A light palette leaves the audience canvas and the transport miniature black, including the area a picture does not cover.
    /// </summary>
    [AvaloniaFact]
    public void Light_palette_keeps_the_audience_fill_black()
    {
        var app = Application.Current!;
        var overlay = new Styles();
        overlay.Resources["Palette_Background"] = Color.Parse("#f6f6f8");
        overlay.Resources["Palette_Surface"] = Colors.White;
        app.Styles.Add(overlay);
        try
        {
            var window = new MediaWindow { Width = 320, Height = 240 };
            window.Show();
            AssertBlack(window.Background);
            AssertBlack(((Panel)window.Content!).Background);
            AssertBlack(window.FindControl<ImageViewer>("ImgViewer")!.Background);
            AssertBlack(window.FindControl<ImageViewer>("IncomingImage")!.Background);
            AssertBlack(window.FindControl<ImageViewer>("IdleImage")!.Background);
            AssertBlack(window.FindControl<VideoSurface>("VideoSurfaceControl")!.Background);
            window.Shutdown();

            Assert.True(app.TryGetResource("TransportBarTheme", null, out var theme));
            var bar = new TransportBar { Theme = (ControlTheme)theme!, Width = 400, Height = 80 };
            var host = new Window { Content = bar, Width = 420, Height = 120 };
            host.Show();
            var preview = bar.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
            AssertBlack(preview.Background);
            host.Close();
        }
        finally
        {
            app.Styles.Remove(overlay);
        }
    }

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

    /// <summary>
    /// The welcome sentence shows while the audience window is idle, including during audio, and hides over a playlist image or video.
    /// </summary>
    [AvaloniaFact]
    public void Audience_text_shows_only_while_idle()
    {
        var image = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(image, [0x89, 0x50, 0x4E, 0x47]);
        try
        {
            var store = new RecordingSettings();
            store.SetSetting(SettingKeys.OverlayText, "Amen");
            var audience = new AudienceViewModel();
            var window = new MediaWindow { DataContext = audience };
            window.AttachOverlay(new AudienceOverlayViewModel(
                new AnnouncingPlayback(),
                AudienceAppearance.Read(store),
                new HeldScheduler(),
                _ => false,
                settings: store));
            window.Show();

            var caption = window.FindControl<AudienceCaption>("OverlayText")!;
            Assert.True(caption.IsVisible);
            Assert.Equal("Amen", caption.Text);

            audience.Show(image);
            Assert.False(caption.IsVisible);

            audience.BeginFade(image);
            Assert.False(caption.IsVisible);

            audience.Show("sermon.mp4");
            Assert.False(caption.IsVisible);

            audience.Show("hymn.mp3");
            Assert.True(caption.IsVisible);
            Assert.Equal("Amen", caption.Text);

            audience.Show("sermon.mp4");
            audience.ClearPresentation();
            Assert.True(caption.IsVisible);
            window.Shutdown();
        }
        finally
        {
            File.Delete(image);
        }
    }

    /// <summary>
    /// The audience sentence uses the saved color, outline, size, and position, and a later edit updates it.
    /// </summary>
    [AvaloniaFact]
    public void Audience_text_uses_color_border_size_and_position()
    {
        var store = new RecordingSettings();
        store.SetSetting(SettingKeys.OverlayText, "Amen");
        store.SetSetting(SettingKeys.OverlayPosition, "TopRight");
        store.SetSetting(SettingKeys.OverlayFontSize, "72");
        store.SetSetting(SettingKeys.OverlayTextColor, "#FF0000");
        store.SetSetting(SettingKeys.OverlayTextAlpha, "50");
        store.SetSetting(SettingKeys.EnableTextBorder, "True");
        store.SetSetting(SettingKeys.EnableTextShadow, "False");

        var window = new MediaWindow { Width = 1000, Height = 500 };
        window.AttachOverlay(new AudienceOverlayViewModel(
            new AnnouncingPlayback(),
            AudienceAppearance.Read(store),
            new HeldScheduler(),
            _ => false,
            settings: store));
        window.Show();

        var caption = window.FindControl<AudienceCaption>("OverlayText")!;
        Assert.Equal("Amen", caption.Text);
        Assert.Equal(72, caption.FontSize);
        Assert.True(caption.ShowBorder);
        Assert.Equal(HorizontalAlignment.Right, caption.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Top, caption.VerticalAlignment);
        Assert.Equal(TextAlignment.Right, caption.LineAlignment);
        Assert.Equal(255, caption.FillColor.R);
        Assert.Equal(0, caption.FillColor.G);
        Assert.Equal(0, caption.FillColor.B);
        Assert.Equal((byte)(50 / 100.0 * 255), caption.FillColor.A);
        Assert.Null(caption.Effect);

        var frame = ((Control)window.Content!).Bounds;
        Assert.True(frame.Width > 0);
        Assert.Equal(frame.Width * 0.01, caption.Margin.Right, 3);
        Assert.Equal(frame.Height * 0.01, caption.Margin.Top, 3);
        Assert.Equal(0, caption.Margin.Left);
        Assert.Equal(0, caption.Margin.Bottom);

        store.SetSetting(SettingKeys.OverlayPosition, "BottomLeft");
        store.SetSetting(SettingKeys.OverlayFontSize, "30");
        store.SetSetting(SettingKeys.OverlayTextColor, "#00FF00");
        store.SetSetting(SettingKeys.EnableTextBorder, "False");
        store.SetSetting(SettingKeys.EnableTextShadow, "True");
        store.SetSetting(SettingKeys.OverlayShadowBlur, "9");
        store.SetSetting(SettingKeys.OverlayShadowDepth, "10");
        store.SetSetting(SettingKeys.OverlayShadowOpacity, "40");
        store.SetSetting(SettingKeys.OverlayShadowColor, "#0000FF");

        Assert.Equal(30, caption.FontSize);
        Assert.False(caption.ShowBorder);
        Assert.Equal(HorizontalAlignment.Left, caption.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Bottom, caption.VerticalAlignment);
        Assert.Equal(0, caption.FillColor.R);
        Assert.Equal(255, caption.FillColor.G);
        var shadow = Assert.IsType<DropShadowEffect>(caption.Effect);
        Assert.Equal(9, shadow.BlurRadius);
        Assert.Equal(0.4, shadow.Opacity, 3);
        Assert.Equal(10 * Math.Cos(Math.PI / 4), shadow.OffsetX, 3);
        Assert.Equal(10 * Math.Cos(Math.PI / 4), shadow.OffsetY, 3);
        Assert.Equal(0, shadow.Color.R);
        Assert.Equal(0, shadow.Color.G);
        Assert.Equal(255, shadow.Color.B);
        window.Shutdown();
    }

    /// <summary>
    /// A still fades in over the idle screen, and the next still fades in over that picture.
    /// </summary>
    [AvaloniaFact]
    public void Stills_fade_in_and_the_next_still_stays_over_the_picture()
    {
        var first = TempPng();
        var second = TempPng();
        var clock = new ManualClock();
        try
        {
            var store = new RecordingSettings();
            store.SetSetting(SettingKeys.OverlayText, "Amen");
            var audience = new AudienceViewModel(visuals: clock);
            var window = new MediaWindow { DataContext = audience };
            window.AttachOverlay(new AudienceOverlayViewModel(
                new AnnouncingPlayback(),
                AudienceAppearance.Read(store),
                new HeldScheduler(),
                _ => false,
                settings: store));
            window.Show();

            var caption = window.FindControl<AudienceCaption>("OverlayText")!;
            var shown = window.FindControl<ImageViewer>("ImgViewer")!;
            var incoming = window.FindControl<ImageViewer>("IncomingImage")!;

            audience.Show(first);
            Assert.True(shown.IsVisible);
            Assert.Equal(0, shown.Opacity);
            Assert.True(caption.IsVisible);

            Finish(clock);
            Assert.Equal(1, shown.Opacity);
            Assert.False(caption.IsVisible);

            audience.Show(second);
            Assert.True(incoming.IsVisible);
            Assert.Equal(0, incoming.Opacity);
            Assert.Equal(1, shown.Opacity);
            Assert.False(caption.IsVisible);
            while (clock.IsRunning)
            {
                Assert.Equal(1, shown.Opacity);
                Assert.False(caption.IsVisible);
                clock.Tick();
            }

            Assert.False(incoming.IsVisible);
            Assert.False(caption.IsVisible);
            window.Shutdown();
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    /// <summary>
    /// Next video fades the held frame away. The new video stays fully visible, and the idle caption stays hidden.
    /// </summary>
    [AvaloniaFact]
    public async Task Next_video_fades_the_held_frame_over_the_new_video()
    {
        var playback = new AnnouncingPlayback();
        var clock = new ManualClock();
        var store = new RecordingSettings();
        store.SetSetting(SettingKeys.OverlayText, "Amen");
        var audience = new AudienceViewModel(playback, visuals: clock);
        var window = new MediaWindow { DataContext = audience };
        window.AttachOverlay(new AudienceOverlayViewModel(
            playback,
            AudienceAppearance.Read(store),
            new HeldScheduler(),
            _ => false,
            settings: store));
        window.Show();

        await playback.PlayAsync("sermon-a.mp4");
        window.VideoSurface!.Present(new VideoFrame(8, 8, 32, new byte[8 * 32]));
        Finish(clock);

        var surface = window.FindControl<VideoSurface>("VideoSurfaceControl")!;
        var hold = window.FindControl<Image>("HoldFrame")!;
        var caption = window.FindControl<AudienceCaption>("OverlayText")!;
        Assert.Equal(1, surface.Opacity);
        Assert.False(caption.IsVisible);

        audience.CaptureOutgoingVideo();
        Assert.True(hold.IsVisible);
        Assert.Equal(1, hold.Opacity);
        Assert.NotNull(hold.Source);

        await playback.PlayAsync("sermon-b.mp4");
        Assert.Equal(1, surface.Opacity);
        var faded = false;
        while (clock.IsRunning)
        {
            Assert.Equal(1, surface.Opacity);
            Assert.False(caption.IsVisible);
            if (hold.Opacity < 1)
                faded = true;
            clock.Tick();
        }

        Assert.True(faded);
        Assert.False(hold.IsVisible);
        Assert.True(surface.IsVisible);
        window.Shutdown();
    }

    private static void AssertBlack(IBrush? brush)
    {
        var fill = Assert.IsType<SolidColorBrush>(brush);
        Assert.Equal(Colors.Black, fill.Color);
    }

    private static void Finish(ManualClock clock)
    {
        var guard = 0;
        while (clock.IsRunning && guard++ < 50)
            clock.Tick();

        Assert.False(clock.IsRunning);
    }

    private static string TempPng()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }

    private sealed class ManualClock : IPlaybackClock
    {
        private Action? _tick;

        public bool IsRunning { get; private set; }

        public void Start(Action tick)
        {
            _tick = tick;
            IsRunning = true;
        }

        public void Stop() => IsRunning = false;

        public void Tick()
        {
            if (IsRunning)
                _tick?.Invoke();
        }
    }

    private sealed class HeldScheduler : IUiScheduler
    {
        public void Post(Action action)
        {
        }
    }

    private sealed class RecordingSettings : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public event EventHandler<SettingChangedEventArgs>? SettingChanged;

        public string GetSetting(string key, string defaultValue = "") =>
            _values.TryGetValue(key, out var value) ? value : defaultValue;

        public void SetSetting(string key, string value)
        {
            var stored = value ?? string.Empty;
            if (_values.TryGetValue(key, out var existing) && existing == stored)
                return;

            _values[key] = stored;
            SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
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
