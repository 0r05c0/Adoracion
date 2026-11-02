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

    private sealed class ListScheduler : Adoracion.Core.Scheduling.IUiScheduler
    {
        private readonly List<Action> _posted;

        public ListScheduler(List<Action> posted) => _posted = posted;

        public void Post(Action action) => _posted.Add(action);
    }

    private static string TempImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }
}
