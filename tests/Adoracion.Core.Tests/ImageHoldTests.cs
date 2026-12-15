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

using System.IO;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// A playlist image stays on the audience window until the operator moves on.
/// </summary>
public class ImageHoldTests
{
    /// <summary>
    /// Playing an image shows the file and does not open it in the media engine.
    /// </summary>
    [Fact]
    public async Task Playing_an_image_does_not_call_play()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, _) = Hold();
            await viewModel.PlayFromLibraryAsync(Image(path));

            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
            Assert.False(playback.IsPlaying);
            Assert.Equal(path, audience.ImagePath);
            Assert.True(audience.IsImageVisible);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// End of track leaves the image on its row.
    /// </summary>
    [Fact]
    public async Task End_of_track_while_an_image_is_showing_does_not_change_the_row()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, session) = Hold();
            viewModel.Add(Image(path));
            viewModel.Add(Audio("Hymn"));
            await viewModel.PlayFromLibraryAsync(Image(path));
            var row = session.NowPlayingIndex;

            await viewModel.HandleEndOfTrackAsync();

            Assert.Equal(row, session.NowPlayingIndex);
            Assert.Equal(path, audience.ImagePath);
            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Next while an image is showing starts the neighbor and clears the still.
    /// </summary>
    [Fact]
    public async Task Next_while_an_image_is_showing_starts_the_neighbor()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, session) = Hold();
            viewModel.Add(Image(path));
            viewModel.Add(Audio("Hymn"));
            await viewModel.PlayFromLibraryAsync(Image(path));

            await viewModel.PlayNextCommand.ExecuteAsync(null);

            Assert.Equal(1, session.NowPlayingIndex);
            Assert.Contains("play:hymn.mp3", playback.Calls);
            Assert.False(audience.IsImageVisible);
            Assert.Null(audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// The operator miniature paints the same path the audience is showing.
    /// </summary>
    [Fact]
    public async Task The_miniature_path_is_the_path_the_audience_is_showing()
    {
        var path = TempImage();
        try
        {
            var (_, audience, viewModel, _) = Hold();
            await viewModel.PlayFromLibraryAsync(Image(path));

            Assert.Equal(audience.ImagePath, audience.MiniaturePath);
            Assert.Equal(path, audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A playback notice that was already queued does not wipe a still shown after it.
    /// </summary>
    [Fact]
    public async Task A_queued_stop_does_not_clear_the_image_just_shown()
    {
        var path = TempImage();
        try
        {
            var playback = new FakePlaybackService();
            var posted = new List<Action>();
            var audience = new AudienceViewModel(playback, new ListScheduler(posted));
            var viewModel = Create(playback, new PlaylistSession(), audience, new RecordingDialogs());
            await viewModel.PlayFromLibraryAsync(Audio("Hymn"));
            posted.ForEach(action => action());
            posted.Clear();

            await viewModel.PlayFromLibraryAsync(Image(path));
            posted.ForEach(action => action());

            Assert.Equal(path, audience.ImagePath);
            Assert.Equal(audience.ImagePath, audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// The next image replaces the one on screen and still does not open in the engine.
    /// </summary>
    [Fact]
    public async Task Next_to_another_image_shows_that_file()
    {
        var first = TempImage();
        var second = TempImage();
        try
        {
            var (playback, audience, viewModel, session) = Hold();
            viewModel.Add(Image(first));
            viewModel.Add(Image(second));
            await viewModel.PlayFromLibraryAsync(Image(first));

            await viewModel.PlayNextCommand.ExecuteAsync(null);

            Assert.Equal(1, session.NowPlayingIndex);
            Assert.Equal(second, audience.ImagePath);
            Assert.Equal(audience.ImagePath, audience.MiniaturePath);
            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    /// <summary>
    /// Audio and video clear the still. The video opens in the engine. An image replaces a playing video.
    /// </summary>
    [Fact]
    public async Task Audio_or_video_clears_the_still()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, _) = Hold();
            await viewModel.PlayFromLibraryAsync(new MediaFile
            {
                Name = "Sermon",
                FilePath = "sermon.mp4",
                Type = MediaType.Video
            });
            await viewModel.PlayFromLibraryAsync(Image(path));

            Assert.True(audience.IsImageVisible);
            Assert.False(audience.IsVideoVisible);
            Assert.Equal(path, audience.MiniaturePath);

            await viewModel.PlayFromLibraryAsync(new MediaFile
            {
                Name = "Sermon",
                FilePath = "sermon.mp4",
                Type = MediaType.Video
            });

            Assert.True(audience.IsVideoVisible);
            Assert.False(audience.IsImageVisible);
            Assert.Null(audience.MiniaturePath);
            Assert.Contains("play:sermon.mp4", playback.Calls);

            await viewModel.PlayFromLibraryAsync(Audio("Hymn"));
            Assert.False(audience.IsVideoVisible);
            Assert.Null(audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Previous while an image is showing wraps and starts the last row.
    /// </summary>
    [Fact]
    public async Task Previous_while_an_image_is_showing_wraps_to_the_last_row()
    {
        var path = TempImage();
        try
        {
            var (playback, _, viewModel, session) = Hold();
            viewModel.Add(Image(path));
            viewModel.Add(Audio("Hymn"));
            await viewModel.PlayFromLibraryAsync(Image(path));

            await viewModel.PlayPreviousCommand.ExecuteAsync(null);

            Assert.Equal(1, session.NowPlayingIndex);
            Assert.Contains("play:hymn.mp3", playback.Calls);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Next on the last image stops, the same as next on the last song.
    /// </summary>
    [Fact]
    public async Task Next_on_the_last_image_stops()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, session) = Hold();
            viewModel.Add(Audio("Hymn"));
            viewModel.Add(Image(path));
            await viewModel.PlayFromLibraryAsync(Image(path));

            await viewModel.PlayNextCommand.ExecuteAsync(null);

            Assert.Equal(-1, session.NowPlayingIndex);
            Assert.False(audience.IsImageVisible);
            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Next while an image row is only selected does not start it.
    /// </summary>
    [Fact]
    public async Task Next_while_stopped_on_an_image_does_not_start_it()
    {
        var path = TempImage();
        try
        {
            var (playback, audience, viewModel, _) = Hold();
            viewModel.Add(Image(path));
            viewModel.Add(Audio("Hymn"));
            viewModel.SelectRowCommand.Execute(viewModel.Items[0]);

            await viewModel.PlayNextCommand.ExecuteAsync(null);

            Assert.False(audience.IsImageVisible);
            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Stop, and removing the image row, take the still down.
    /// </summary>
    [Fact]
    public async Task Stop_and_removing_the_row_clear_the_image()
    {
        var path = TempImage();
        try
        {
            var playback = new FakePlaybackService();
            var session = new PlaylistSession();
            var audience = new AudienceViewModel(playback);
            var viewModel = Create(playback, session, audience, new RecordingDialogs());
            var player = new PlayerViewModel(
                playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), session, audience: audience);
            await viewModel.PlayFromLibraryAsync(Image(path));

            await player.StopCommand.ExecuteAsync(null);

            Assert.False(audience.IsImageVisible);
            Assert.Equal(-1, session.NowPlayingIndex);

            await viewModel.PlayFromLibraryAsync(Image(path));
            viewModel.Remove(session.NowPlayingIndex);
            Assert.False(audience.IsImageVisible);
            Assert.Empty(viewModel.Items);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Clear All while the image is showing keeps that row and the still.
    /// </summary>
    [Fact]
    public async Task Clear_while_an_image_is_showing_keeps_that_row()
    {
        var path = TempImage();
        try
        {
            var (_, audience, viewModel, _) = Hold();
            viewModel.Add(Audio("Hymn"));
            await viewModel.PlayFromLibraryAsync(Image(path));

            await viewModel.ClearCommand.ExecuteAsync(null);

            Assert.Single(viewModel.Items);
            Assert.Equal(path, audience.ImagePath);
            Assert.Equal(audience.ImagePath, audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A missing image sets the flag, shows the dialog, and does not throw.
    /// </summary>
    [Fact]
    public async Task A_missing_image_sets_the_flag_and_shows_the_dialog()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);
        var dialogs = new RecordingDialogs();
        var viewModel = Create(playback, new PlaylistSession(), audience, dialogs);

        await viewModel.PlayFromLibraryAsync(Image(missing));

        Assert.True(viewModel.Items[0].IsMissing);
        Assert.True(audience.IsMissing);
        Assert.False(audience.IsImageVisible);
        Assert.Contains(dialogs.Errors, message => message.Contains("The file is missing.", StringComparison.Ordinal));
        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
    }

    /// <summary>
    /// A path check that throws is reported as a missing file.
    /// </summary>
    [Fact]
    public async Task An_unreadable_image_does_not_throw()
    {
        var playback = new FakePlaybackService();
        var dialogs = new RecordingDialogs();
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(
            session,
            playback,
            dialogs,
            audience: new AudienceViewModel(playback),
            fileExists: _ => throw new IOException("unreadable"));

        await viewModel.PlayFromLibraryAsync(Image(Path.Combine(Path.GetTempPath(), "slide.png")));

        Assert.True(viewModel.Items[0].IsMissing);
        Assert.Single(dialogs.Errors);
    }

    /// <summary>
    /// Crossfade does not ramp an image. The next song still fades in when the switch is on.
    /// </summary>
    [Fact]
    public async Task Crossfade_skips_an_image_and_still_fades_the_next_song()
    {
        var path = TempImage();
        try
        {
            var playback = new FakePlaybackService();
            playback.SetVolume(80);
            var clock = new ManualPlaybackClock();
            var settings = new FakeSettingsStore();
            settings.SetSetting(SettingKeys.Crossfade, "true");
            var fade = new Crossfade(playback, settings, clock);
            var audience = new AudienceViewModel(playback);
            var viewModel = new PlaylistViewModel(
                new PlaylistSession(),
                playback,
                new RecordingDialogs(),
                settings,
                crossfade: fade,
                audience: audience);
            await viewModel.PlayFromLibraryAsync(Image(path));

            Assert.Equal(new[] { "volume:80" }, playback.Calls);
            Assert.Equal(path, audience.MiniaturePath);

            viewModel.Add(Audio("Hymn"));
            var next = viewModel.PlayNextCommand.ExecuteAsync(null);
            Finish(clock, next);
            await next;

            var calls = playback.Calls.ToList();
            var playAt = calls.LastIndexOf("play:hymn.mp3");
            Assert.True(playAt > 0);
            Assert.Equal("volume:0", calls.Take(playAt).Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
            Assert.Equal(80, playback.Volume);
            Assert.Null(audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Transport play of a selected image shows it and does not call the engine.
    /// </summary>
    [Fact]
    public async Task Transport_play_of_an_image_does_not_call_play()
    {
        var path = TempImage();
        try
        {
            var playback = new FakePlaybackService();
            var session = new PlaylistSession();
            var audience = new AudienceViewModel(playback);
            var viewModel = Create(playback, session, audience, new RecordingDialogs());
            var player = new PlayerViewModel(
                playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), session, audience: audience);
            player.StartSelection = viewModel.StartTransportPlayAsync;
            viewModel.Add(Image(path));
            viewModel.SelectRowCommand.Execute(viewModel.Items[0]);

            await player.TogglePlayPauseCommand.ExecuteAsync(null);
            await player.TogglePlayPauseCommand.ExecuteAsync(null);

            Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
            Assert.Equal(path, audience.ImagePath);
            Assert.Equal(audience.ImagePath, audience.MiniaturePath);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static (FakePlaybackService Playback, AudienceViewModel Audience, PlaylistViewModel ViewModel, PlaylistSession Session) Hold()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var audience = new AudienceViewModel(playback);
        return (playback, audience, Create(playback, session, audience, new RecordingDialogs()), session);
    }

    private static PlaylistViewModel Create(
        FakePlaybackService playback,
        PlaylistSession session,
        AudienceViewModel audience,
        RecordingDialogs dialogs) =>
        new(session, playback, dialogs, audience: audience);

    private static void Finish(ManualPlaybackClock clock, Task transition)
    {
        var guard = 0;
        while (!transition.IsCompleted && guard++ < 40)
            clock.Tick();
    }

    private static string TempImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }

    private static MediaFile Image(string path) => new()
    {
        Name = "Slide",
        FilePath = path,
        Type = MediaType.Image
    };

    private static MediaFile Audio(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private sealed class ListScheduler : IUiScheduler
    {
        private readonly List<Action> _posted;

        public ListScheduler(List<Action> posted) => _posted = posted;

        public void Post(Action action) => _posted.Add(action);
    }

    private sealed class RecordingDialogs : IDialogService
    {
        public List<string> Errors { get; } = [];

        public Task<DialogOutcome> ConfirmAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title)
        {
            Errors.Add(message);
            return Task.FromResult(DialogOutcome.Accept);
        }
    }

    private sealed class IdlePicker : IFilePickerService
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
