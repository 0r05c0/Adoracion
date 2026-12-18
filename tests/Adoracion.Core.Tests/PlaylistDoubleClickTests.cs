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
/// Double-click starts a playlist row. A single click only selects it.
/// </summary>
public class PlaylistDoubleClickTests
{
    /// <summary>
    /// Double-click plays that row, and the audience follows the new item.
    /// </summary>
    [Fact]
    public async Task Double_click_plays_that_index()
    {
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);
        var session = new PlaylistSession();
        var viewModel = Create(playback, session, audience, fileExists: _ => true);
        viewModel.Add(Audio("Holy"));
        viewModel.Add(Video("Sermon"));
        await viewModel.PlayRowAsync(viewModel.Items[0]);

        await viewModel.PlayRowAsync(viewModel.Items[1]);

        Assert.Equal(1, session.NowPlayingIndex);
        Assert.Contains("play:sermon.mp4", playback.Calls);
        Assert.False(viewModel.Items[0].IsCurrent);
        Assert.True(viewModel.Items[1].IsCurrent);
        Assert.True(audience.IsVideoVisible);
    }

    /// <summary>
    /// One click, and a second click, only move the selection.
    /// </summary>
    [Fact]
    public async Task A_second_single_click_does_not_play()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var viewModel = Create(playback, session, fileExists: _ => true);
        viewModel.Add(Audio("Holy"));
        viewModel.Add(Audio("Worthy"));

        viewModel.SelectRowCommand.Execute(viewModel.Items[0]);
        viewModel.SelectRowCommand.Execute(viewModel.Items[1]);

        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        Assert.Equal(-1, session.NowPlayingIndex);
        Assert.True(viewModel.Items[1].IsSelected);

        await viewModel.PlayRowAsync(viewModel.Items[1]);
        var plays = PlayCalls(playback);
        viewModel.SelectRowCommand.Execute(viewModel.Items[0]);

        Assert.Equal(plays, PlayCalls(playback));
        Assert.True(viewModel.Items[0].IsSelected);
        Assert.True(viewModel.Items[1].IsCurrent);
        Assert.Equal(1, session.NowPlayingIndex);
    }

    /// <summary>
    /// A missing file shows the dialog and leaves the playing row alone.
    /// </summary>
    [Fact]
    public async Task A_missing_path_calls_the_dialog_and_does_not_play()
    {
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);
        var dialogs = new RecordingDialogs();
        var session = new PlaylistSession();
        var viewModel = Create(playback, session, audience, dialogs, path => path == "sermon.mp4");
        viewModel.Add(Video("Sermon"));
        viewModel.Add(Audio("Gone"));
        await viewModel.PlayRowAsync(viewModel.Items[0]);
        viewModel.SelectRowCommand.Execute(viewModel.Items[1]);
        var plays = PlayCalls(playback);

        await viewModel.PlayRowAsync(viewModel.Items[1]);

        Assert.Equal(plays, PlayCalls(playback));
        Assert.Equal(0, session.NowPlayingIndex);
        Assert.True(viewModel.Items[0].IsCurrent);
        Assert.True(viewModel.Items[1].IsMissing);
        Assert.True(viewModel.Items[1].IsSelected);
        Assert.True(audience.IsVideoVisible);
        var error = Assert.Single(dialogs.Errors);
        Assert.Contains("The file is missing.", error, StringComparison.Ordinal);
        Assert.Contains("gone.mp3", error, StringComparison.Ordinal);
    }

    /// <summary>
    /// Crossfade on fades out of the current item and back up to the operator volume.
    /// </summary>
    [Fact]
    public async Task Crossfade_on_ramps_the_volume()
    {
        var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        var session = new PlaylistSession();
        var viewModel = Create(playback, session, settings: settings, crossfade: fade, fileExists: _ => true);
        viewModel.Add(Audio("Holy"));
        viewModel.Add(Audio("Worthy"));
        await playback.PlayAsync("holy.mp3");
        playback.SetVolume(80);
        session.BeginPlayback(0);
        viewModel.Refresh();

        var transition = viewModel.PlayRowAsync(viewModel.Items[1]);
        Finish(clock, transition);
        await transition;

        var calls = playback.Calls.ToList();
        var playAt = calls.LastIndexOf("play:worthy.mp3");
        var before = calls.Take(playAt).Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToArray();
        Assert.True(playAt > 0);
        Assert.Contains("volume:40", before);
        Assert.Equal("volume:0", before[^1]);
        Assert.Equal(80, playback.Volume);
        Assert.Equal(1, session.NowPlayingIndex);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// Double-clicking another video after a crossfade pause restores the operator volume instead of staying muted.
    /// </summary>
    [Fact]
    public async Task Double_click_after_crossfade_pause_restores_volume()
    {
        var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        var session = new PlaylistSession();
        using var player = new PlayerViewModel(
            playback,
            new IdlePicker(),
            new ImmediateScheduler(),
            clock,
            session,
            crossfade: fade);
        var viewModel = Create(playback, session, settings: settings, crossfade: fade, fileExists: _ => true);
        viewModel.Add(Video("First"));
        viewModel.Add(Video("Second"));

        var startFirst = viewModel.PlayRowAsync(viewModel.Items[0]);
        Finish(clock, startFirst);
        await startFirst;
        Assert.Equal(80, playback.Volume);

        var pause = player.TogglePlayPauseCommand.ExecuteAsync(null);
        Finish(clock, pause);
        await pause;
        Assert.False(playback.IsPlaying);
        Assert.Equal(0, playback.Volume);

        var startSecond = viewModel.PlayRowAsync(viewModel.Items[1]);
        Finish(clock, startSecond);
        await startSecond;

        Assert.Equal(1, session.NowPlayingIndex);
        Assert.Contains("play:second.mp4", playback.Calls);
        Assert.Equal(80, playback.Volume);
    }

    /// <summary>
    /// Crossfade off replaces the current item at the operator volume.
    /// </summary>
    [Fact]
    public async Task Crossfade_off_starts_at_the_current_volume()
    {
        var playback = new FakePlaybackService();
        playback.SetVolume(70);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        var fade = new Crossfade(playback, settings, clock);
        var session = new PlaylistSession();
        var viewModel = Create(playback, session, settings: settings, crossfade: fade, fileExists: _ => true);
        viewModel.Add(Audio("Holy"));
        viewModel.Add(Audio("Worthy"));

        await viewModel.PlayRowAsync(viewModel.Items[0]);
        await viewModel.PlayRowAsync(viewModel.Items[1]);

        Assert.Contains("play:worthy.mp3", playback.Calls);
        Assert.Equal(1, session.NowPlayingIndex);
        Assert.False(viewModel.Items[0].IsCurrent);
        Assert.Equal(70, playback.Volume);
        Assert.DoesNotContain(playback.Calls, call => call == "volume:0");
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// An image stays on the audience window. Crossfade does not ramp it, and the current item stops.
    /// </summary>
    [Fact]
    public async Task Double_click_on_an_image_does_not_crossfade()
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
            var session = new PlaylistSession();
            var viewModel = Create(playback, session, audience, settings: settings, crossfade: fade);
            viewModel.Add(Audio("Holy"));
            viewModel.Add(Image(path));
            await playback.PlayAsync("holy.mp3");
            playback.SetVolume(80);
            session.BeginPlayback(0);
            viewModel.Refresh();
            var volumes = VolumeCalls(playback);

            var held = viewModel.PlayRowAsync(viewModel.Items[1]);
            Finish(clock, held);
            await held;

            Assert.Equal(volumes, VolumeCalls(playback));
            Assert.Equal(new[] { "play:holy.mp3" }, PlayCalls(playback));
            Assert.Contains("stop", playback.Calls);
            Assert.Equal(1, session.NowPlayingIndex);
            Assert.Equal(path, audience.ImagePath);
            Assert.Equal(path, audience.MiniaturePath);
            Assert.Equal(80, playback.Volume);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static PlaylistViewModel Create(
        FakePlaybackService playback,
        PlaylistSession session,
        AudienceViewModel? audience = null,
        RecordingDialogs? dialogs = null,
        Func<string?, bool>? fileExists = null,
        ISettingsStore? settings = null,
        Crossfade? crossfade = null) =>
        new(session, playback, dialogs ?? new RecordingDialogs(), settings, crossfade: crossfade, audience: audience, fileExists: fileExists);

    private static void Finish(ManualPlaybackClock clock, Task transition)
    {
        var guard = 0;
        while (!transition.IsCompleted && guard++ < 40)
            clock.Tick();
    }

    private static string[] PlayCalls(FakePlaybackService playback) =>
        playback.Calls.Where(call => call.StartsWith("play:", StringComparison.Ordinal)).ToArray();

    private static string[] VolumeCalls(FakePlaybackService playback) =>
        playback.Calls.Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToArray();

    private static string TempImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }

    private static MediaFile Audio(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static MediaFile Video(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp4",
        Type = MediaType.Video
    };

    private static MediaFile Image(string path) => new()
    {
        Name = "Slide",
        FilePath = path,
        Type = MediaType.Image
    };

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

    private sealed class ImmediateScheduler : IUiScheduler
    {
        public void Post(Action action) => action();
    }
}
