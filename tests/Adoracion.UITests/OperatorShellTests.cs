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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Playlists;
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
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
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
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 900, Height = 600 };
        window.Show();

        var preview = window.Preview!;
        preview.Present(new Adoracion.Core.Media.VideoFrame(1280, 720, 1280 * 4, new byte[1280 * 720 * 4]));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(preview.Bounds.Width <= 120, $"preview width {preview.Bounds.Width}");
        Assert.True(preview.Bounds.Height <= 65, $"preview height {preview.Bounds.Height}");
        window.Close();
    }

    /// <summary>
    /// The miniature sits to the right of the level card and to the left of the playback buttons.
    /// </summary>
    [AvaloniaFact]
    public void Preview_sits_to_the_right_of_the_level_card()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 900, Height = 600 };
        window.Show();
        window.UpdateLayout();

        var levels = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Levels");
        var preview = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        var previous = window.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_Previous");
        var levelsRight = levels.TranslatePoint(new Point(levels.Bounds.Width, 0), window)!.Value.X;
        var previewLeft = preview.TranslatePoint(new Point(0, 0), window)!.Value.X;
        var previewRight = preview.TranslatePoint(new Point(preview.Bounds.Width, 0), window)!.Value.X;
        var previousLeft = previous.TranslatePoint(new Point(0, 0), window)!.Value.X;

        Assert.True(previewLeft > levelsRight, $"preview {previewLeft} is not right of the level card {levelsRight}");
        Assert.True(previousLeft > previewRight, $"previous {previousLeft} is not right of preview {previewRight}");
        Assert.Equal(levels.Bounds.Height, preview.Bounds.Height);
        window.Close();
    }

    /// <summary>
    /// An idle player keeps the seek thumb at the start, not at the end of an empty range.
    /// </summary>
    [AvaloniaFact]
    public void Idle_seek_thumb_rests_at_the_start()
    {
        var player = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        window.Show();

        var seek = window.GetVisualDescendants().OfType<Slider>().First(slider => slider.Name == "PART_Seek");
        seek.UpdateLayout();

        Assert.Equal(0, seek.GetVisualDescendants().OfType<Thumb>().Single().Bounds.X);
        window.Close();
    }

    /// <summary>
    /// The miniature drops its picture when the audience window hides the video.
    /// </summary>
    [AvaloniaFact]
    public void Preview_clears_when_the_audience_hides_video()
    {
        var audience = new AudienceViewModel();
        var window = new MainWindow { DataContext = new object(), Width = 900, Height = 600 };
        window.Show();
        audience.Show("sermon.mp4");
        window.Preview!.Present(new Adoracion.Core.Media.VideoFrame(4, 4, 16, new byte[4 * 16]));
        window.MatchAudience(audience);
        Assert.True(window.Preview.HasFrame);

        audience.Show("hymn.mp3");
        window.MatchAudience(audience);

        Assert.False(audience.IsVideoVisible);
        Assert.False(window.Preview.HasFrame);
        window.Close();
    }

    /// <summary>
    /// While the audience is idle, the miniature shows the welcome verse.
    /// </summary>
    [AvaloniaFact]
    public void Idle_verse_shows_inside_the_miniature()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 1100, Height = 720 };
        var overlay = new AudienceOverlayViewModel(
            new IdlePlayback(),
            AudienceAppearance.Read(new MemorySettings()),
            new ImmediateScheduler());
        window.UseOverlay(overlay);
        window.MatchAudience(new AudienceViewModel());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var preview = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        var caption = preview.GetVisualDescendants().OfType<Adoracion.App.Controls.AudienceCaption>().Single();
        Assert.True(caption.IsVisible);
        Assert.Equal(AudienceAppearance.FallbackText, caption.Text);
        Assert.True(caption.Bounds.Width <= preview.Bounds.Width + 1, $"caption width {caption.Bounds.Width} exceeds preview {preview.Bounds.Width}");
        Assert.True(caption.Bounds.Height > caption.FontSize, $"caption height {caption.Bounds.Height} stayed on one line");
        window.Close();
    }

    /// <summary>
    /// The small preview matches the visualizer card, and the rounded frame sits on top of the picture.
    /// </summary>
    [AvaloniaFact]
    public void Miniature_matches_the_visualizer_card_and_draws_the_frame_on_top()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var levels = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Levels");
        var preview = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        var bezel = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_PreviewBezel");
        var surface = preview.GetVisualDescendants().OfType<Adoracion.App.Controls.VideoSurface>().Single();
        Assert.Equal(levels.Bounds.Width, preview.Bounds.Width);
        Assert.Equal(levels.Bounds.Height, preview.Bounds.Height);
        Assert.Equal(new Thickness(1), bezel.BorderThickness);
        Assert.False(bezel.IsHitTestVisible);
        Assert.True(preview.GetVisualDescendants().ToList().IndexOf(bezel) > preview.GetVisualDescendants().ToList().IndexOf(surface));

        viewModel.TogglePreviewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var large = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LibraryPreview");
        var largeBezel = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LibraryPreviewBezel");
        var largeSurface = large.GetVisualDescendants().OfType<Adoracion.App.Controls.VideoSurface>().Single();
        Assert.True(large.IsEffectivelyVisible);
        Assert.Equal(new Thickness(1), largeBezel.BorderThickness);
        Assert.True(large.GetVisualDescendants().ToList().IndexOf(largeBezel) > large.GetVisualDescendants().ToList().IndexOf(largeSurface));
        window.Close();
    }

    /// <summary>
    /// Turning the miniature off hides both previews and gives the library list its full height.
    /// </summary>
    [AvaloniaFact]
    public void Hiding_the_miniature_removes_the_preview()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var library = window.FindControl<LibraryView>("Library")!;
        var preview = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        Assert.True(preview.IsEffectivelyVisible);
        var libraryHeight = library.Bounds.Height;

        viewModel.TogglePreviewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.True(library.Bounds.Height < libraryHeight, $"library height {library.Bounds.Height} was {libraryHeight}");

        viewModel.ShowMiniature = false;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.False(preview.IsEffectivelyVisible);
        Assert.False(window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LibraryPreview").IsEffectivelyVisible);
        Assert.Equal(libraryHeight, library.Bounds.Height);
        window.Close();
    }

    /// <summary>
    /// A click on the miniature moves it under the library and shortens the list. A second click puts it back.
    /// </summary>
    [AvaloniaFact]
    public void Clicking_the_miniature_expands_it_under_the_library()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var library = window.FindControl<LibraryView>("Library")!;
        var playlist = window.FindControl<PlaylistView>("Playlist")!;
        var miniature = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        var large = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LibraryPreview");
        Assert.True(miniature.IsEffectivelyVisible);
        Assert.False(large.IsEffectivelyVisible);
        var libraryHeight = library.Bounds.Height;

        Press(miniature, window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(viewModel.IsPreviewExpanded);
        Assert.False(miniature.IsEffectivelyVisible);
        Assert.True(large.IsEffectivelyVisible);
        Assert.True(library.Bounds.Height < libraryHeight, $"library height {library.Bounds.Height} was {libraryHeight}");
        Assert.True(large.Bounds.Width > 120, $"large width {large.Bounds.Width}");
        Assert.True(large.Bounds.Height > 65, $"large height {large.Bounds.Height}");

        var largeTop = large.TranslatePoint(default, window)!.Value.Y;
        var libraryBottom = library.TranslatePoint(new Point(0, library.Bounds.Height), window)!.Value.Y;
        Assert.True(largeTop >= libraryBottom - 1, $"preview top {largeTop} is above library bottom {libraryBottom}");

        var largeRight = large.TranslatePoint(new Point(large.Bounds.Width, 0), window)!.Value.X;
        var playlistLeft = playlist.TranslatePoint(default, window)!.Value.X;
        Assert.True(largeRight <= playlistLeft + 1, $"preview right {largeRight} overlaps playlist {playlistLeft}");

        Press(large, window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.False(viewModel.IsPreviewExpanded);
        Assert.True(miniature.IsEffectivelyVisible);
        Assert.False(large.IsEffectivelyVisible);
        Assert.Equal(120, miniature.Bounds.Width);
        Assert.Equal(65, miniature.Bounds.Height);
        Assert.Equal(libraryHeight, library.Bounds.Height);
        window.Close();
    }

    /// <summary>
    /// The picture stays on the preview after it moves into the library and back.
    /// </summary>
    [AvaloniaFact]
    public void The_picture_follows_the_preview_when_it_moves()
    {
        var viewModel = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = viewModel, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var small = window.Preview!;
        window.ShowPreviewFrame(new Adoracion.Core.Media.VideoFrame(64, 36, 64 * 4, new byte[64 * 36 * 4]));
        Assert.True(small.HasFrame);

        var miniature = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Preview");
        Press(miniature, window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.NotSame(small, window.Preview);
        Assert.True(window.Preview!.HasFrame);
        Assert.True(window.Preview.Bounds.Width > 120, $"preview width {window.Preview.Bounds.Width}");

        var large = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LibraryPreview");
        Press(large, window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Same(small, window.Preview);
        Assert.True(window.Preview!.HasFrame);
        Assert.True(window.Preview.Bounds.Width <= 120, $"preview width {window.Preview.Bounds.Width}");
        window.Close();
    }

    private static void Press(Control origin, Window window)
    {
        var at = origin.TranslatePoint(new Point(origin.Bounds.Width / 2, origin.Bounds.Height / 2), window)!.Value;
        origin.RaiseEvent(new PointerPressedEventArgs(
            origin,
            new Pointer(1, PointerType.Mouse, true),
            window,
            at,
            1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));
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
