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
/// Audience image, video, missing file, and fade states.
/// </summary>
public class AudienceViewModelTests
{
    /// <summary>
    /// An image path shows the image. A video path shows video. Stopping video returns to idle.
    /// </summary>
    [Fact]
    public void Image_and_video_choose_different_states()
    {
        var image = TempImage();
        try
        {
            var audience = new AudienceViewModel();
            audience.Show(image);
            Assert.Equal(AudiencePhase.ImageShowing, audience.Phase);
            Assert.True(audience.IsImageVisible);
            Assert.False(audience.IsVideoVisible);

            audience.Show("sermon.mp4");
            Assert.Equal(AudiencePhase.VideoPlaying, audience.Phase);
            Assert.True(audience.IsVideoVisible);
            Assert.False(audience.IsImageVisible);

            audience.StopVideo();
            Assert.Equal(AudiencePhase.Idle, audience.Phase);
        }
        finally
        {
            File.Delete(image);
        }
    }

    /// <summary>
    /// The audience follows the playback port: a video shows, an audio file clears it, and stop returns to idle.
    /// </summary>
    [Fact]
    public async Task Playback_events_drive_the_audience()
    {
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);

        await playback.PlayAsync("sermon.mp4");
        Assert.Equal(AudiencePhase.VideoPlaying, audience.Phase);
        Assert.True(audience.IsVideoVisible);

        await playback.PlayAsync("hymn.mp3");
        Assert.False(audience.IsVideoVisible);

        await playback.PlayAsync("sermon.mp4");
        playback.Stop();
        Assert.Equal(AudiencePhase.Idle, audience.Phase);
    }

    /// <summary>
    /// A port event from a worker thread goes through the scheduler.
    /// </summary>
    [Fact]
    public async Task Playback_events_use_the_scheduler()
    {
        var playback = new FakePlaybackService();
        var posted = new List<Action>();
        var audience = new AudienceViewModel(playback, new ListScheduler(posted));

        await playback.PlayAsync("sermon.mp4");
        Assert.False(audience.IsVideoVisible);

        posted.ForEach(action => action());
        Assert.True(audience.IsVideoVisible);
    }

    /// <summary>
    /// A missing image sets the flag and returns to idle.
    /// </summary>
    [Fact]
    public void Missing_image_returns_to_idle()
    {
        var audience = new AudienceViewModel();
        audience.Show(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png"));

        Assert.True(audience.IsMissing);
        Assert.Equal(AudiencePhase.Idle, audience.Phase);
    }

    /// <summary>
    /// A fade starts, then the next image is showing.
    /// </summary>
    [Fact]
    public void Fade_starts_and_then_completes()
    {
        var first = TempImage();
        var second = TempImage();
        try
        {
            var audience = new AudienceViewModel();
            audience.Show(first);
            audience.BeginFade(second);
            Assert.Equal(AudiencePhase.ImageFading, audience.Phase);
            Assert.True(audience.IsImageVisible);

            audience.CompleteFade();
            Assert.Equal(AudiencePhase.ImageShowing, audience.Phase);
            Assert.Equal(second, audience.ImagePath);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    /// <summary>
    /// Play fades the picture in over idle. Stop fades that picture back to idle.
    /// </summary>
    [Fact]
    public void Play_fades_in_and_stop_fades_to_idle()
    {
        var image = TempImage();
        var clock = new ManualPlaybackClock();
        try
        {
            var audience = new AudienceViewModel(visuals: clock);
            audience.Show(image);
            Assert.Equal(0, audience.ImageOpacity);
            Assert.False(audience.CoversIdle);
            Assert.True(audience.IsImageVisible);

            Finish(clock);
            Assert.Equal(1, audience.ImageOpacity);
            Assert.True(audience.CoversIdle);

            audience.ClearPresentation();
            Assert.Equal(AudiencePhase.ImageShowing, audience.Phase);
            clock.Tick();
            Assert.True(audience.ImageOpacity < 1);
            Assert.False(audience.CoversIdle);

            Finish(clock);
            Assert.Equal(AudiencePhase.Idle, audience.Phase);
            Assert.Equal(0, audience.ImageOpacity);
        }
        finally
        {
            File.Delete(image);
        }
    }

    /// <summary>
    /// Next and previous dissolve one still into the next. The idle wallpaper stays covered.
    /// </summary>
    [Fact]
    public void Next_still_fades_from_the_outgoing_picture()
    {
        var first = TempImage();
        var second = TempImage();
        var clock = new ManualPlaybackClock();
        try
        {
            var audience = new AudienceViewModel(visuals: clock);
            audience.Show(first);
            Finish(clock);

            audience.Show(second);
            Assert.Equal(first, audience.ImagePath);
            Assert.Equal(second, audience.IncomingImagePath);
            Assert.Equal(1, audience.ImageOpacity);
            Assert.Equal(0, audience.IncomingOpacity);
            while (clock.IsRunning)
            {
                Assert.Equal(first, audience.ImagePath);
                Assert.Equal(1, audience.ImageOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.Equal(second, audience.ImagePath);
            Assert.False(audience.IsIncomingVisible);
            Assert.True(audience.CoversIdle);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    /// <summary>
    /// Next between videos fades the held frame off the new video. The idle wallpaper stays covered.
    /// </summary>
    [Fact]
    public async Task Next_video_fades_the_held_frame_and_keeps_the_picture_covered()
    {
        var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var audience = new AudienceViewModel(playback, visuals: clock);
        audience.OutgoingHoldRequested += (_, _) => audience.ArmHold();

        await playback.PlayAsync("sermon-a.mp4");
        Finish(clock);
        Assert.True(audience.CoversIdle);

        audience.CaptureOutgoingVideo();
        await playback.PlayAsync("sermon-b.mp4");
        Assert.Equal(1, audience.VideoOpacity);
        Assert.Equal(1, audience.HoldOpacity);
        while (clock.IsRunning)
        {
            Assert.Equal(1, audience.VideoOpacity);
            Assert.True(audience.CoversIdle);
            clock.Tick();
        }

        Assert.Equal(0, audience.HoldOpacity);
        Assert.True(audience.IsVideoVisible);
        Assert.True(audience.CoversIdle);
    }

    /// <summary>
    /// A video change without a copied frame stays on the picture. It does not open the idle wallpaper.
    /// </summary>
    [Fact]
    public async Task Next_video_without_a_held_frame_does_not_reveal_idle()
    {
        var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var audience = new AudienceViewModel(playback, visuals: clock);

        await playback.PlayAsync("sermon-a.mp4");
        Finish(clock);
        await playback.PlayAsync("sermon-b.mp4");

        Assert.Equal(1, audience.VideoOpacity);
        Assert.True(audience.CoversIdle);
        Assert.False(clock.IsRunning);
        Assert.Equal(AudiencePhase.VideoPlaying, audience.Phase);
    }

    /// <summary>
    /// A still and a video dissolve into each other. Idle stays covered for the whole change.
    /// </summary>
    [Fact]
    public async Task Still_and_video_fade_into_each_other()
    {
        var image = TempImage();
        var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        try
        {
            var audience = new AudienceViewModel(playback, visuals: clock);
            audience.Show(image);
            Finish(clock);

            await playback.PlayAsync("sermon.mp4");
            Assert.Equal(1, audience.VideoOpacity);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.VideoOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.False(audience.IsImageVisible);
            audience.Show(image);
            Assert.Equal(1, audience.VideoOpacity);
            Assert.Equal(0, audience.ImageOpacity);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.VideoOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.Equal(image, audience.ImagePath);
            Assert.False(audience.IsVideoVisible);
            Assert.True(audience.CoversIdle);
        }
        finally
        {
            File.Delete(image);
        }
    }

    private sealed class ListScheduler : Adoracion.Core.Scheduling.IUiScheduler
    {
        private readonly List<Action> _posted;

        public ListScheduler(List<Action> posted) => _posted = posted;

        public void Post(Action action) => _posted.Add(action);
    }

    private static void Finish(ManualPlaybackClock clock)
    {
        var guard = 0;
        while (clock.IsRunning && guard++ < 50)
            clock.Tick();

        Assert.False(clock.IsRunning);
    }

    private static string TempImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }
}
