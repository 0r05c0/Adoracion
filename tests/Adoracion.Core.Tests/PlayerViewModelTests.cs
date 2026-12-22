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
using System.IO;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks transport commands without Avalonia or a media engine.
/// </summary>
public class PlayerViewModelTests
{
    /// <summary>
    /// Play, pause, stop, and seek go through the playback port.
    /// </summary>
    [Fact]
    public void Play_pause_stop_and_seek()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);

        player.TogglePlayPauseCommand.Execute(null);
        Assert.True(player.IsPlaying);
        Assert.True(clock.IsRunning);

        player.TogglePlayPauseCommand.Execute(null);
        Assert.False(player.IsPlaying);
        Assert.False(clock.IsRunning);

        player.StopCommand.Execute(null);
        Assert.Contains("stop", playback.Calls);

        player.CurrentTimeMs = 1_500;
        Assert.Equal(1_500, playback.GetTime());
        Assert.Contains("seek:1500", playback.Calls);
    }

    /// <summary>
    /// Volume outside 0 to 100 is clamped before it reaches the port.
    /// </summary>
    [Fact]
    public void Volume_stays_inside_the_port_range()
    {
        using var playback = new FakePlaybackService();
        using var player = Create(playback, new ManualPlaybackClock());

        Assert.Equal(80, playback.Volume);

        player.Volume = 140;
        Assert.Equal(PlayerViewModel.MaximumVolume, player.Volume);
        Assert.Equal(100, playback.Volume);

        player.Volume = -20;
        Assert.Equal(PlayerViewModel.MinimumVolume, player.Volume);
        Assert.Equal(0, playback.Volume);
    }

    /// <summary>
    /// The transport title is the playing file name, and stop clears it.
    /// </summary>
    [Fact]
    public void Now_playing_title_follows_the_playing_row()
    {
        using var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        session.Insert(new Adoracion.Core.Media.MediaFile { Name = "Holy.mp3", FilePath = "holy.mp3", Type = Adoracion.Core.Media.MediaType.Audio });
        using var player = new PlayerViewModel(playback, new UnusedFilePicker(), new ImmediateScheduler(), new ManualPlaybackClock(), session);

        Assert.Equal(string.Empty, player.NowPlayingTitle);

        session.BeginPlayback(0);
        Assert.Equal("Holy.mp3", player.NowPlayingTitle);

        session.StopPlayback();
        Assert.Equal(string.Empty, player.NowPlayingTitle);
    }

    /// <summary>
    /// The card bars follow published levels. Silence, pause, and stop leave them short.
    /// </summary>
    [Fact]
    public void Card_bars_follow_levels_and_reset()
    {
        using var playback = new FakePlaybackService();
        using var player = Create(playback, new ManualPlaybackClock());
        var loud = new double[VisualizerBars.CardCount];
        loud[0] = 1;

        Assert.Equal(VisualizerBars.CardCount, player.CardBars.Count);
        Assert.All(player.CardBars, bar => Assert.Equal(VisualizerBars.Rest, bar.Scale));

        playback.SetVisualizerLevels(loud);
        Assert.Equal(1, player.CardBars[0].Scale);
        Assert.Equal(VisualizerBars.Rest, player.CardBars[1].Scale);

        playback.SetVisualizerLevels(new double[VisualizerBars.CardCount]);
        Assert.All(player.CardBars, bar => Assert.Equal(VisualizerBars.Rest, bar.Scale));

        playback.SetVisualizerLevels(loud);
        player.TogglePlayPauseCommand.Execute(null);
        player.TogglePlayPauseCommand.Execute(null);
        Assert.All(player.CardBars, bar => Assert.Equal(VisualizerBars.Rest, bar.Scale));

        playback.SetVisualizerLevels(loud);
        player.StopCommand.Execute(null);
        Assert.All(player.CardBars, bar => Assert.Equal(VisualizerBars.Rest, bar.Scale));
    }

    /// <summary>
    /// Time remaining uses the same format as the transport clock.
    /// </summary>
    [Fact]
    public void Remaining_text_uses_the_transport_format()
    {
        using var playback = new FakePlaybackService { Duration = 120_000 };
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);

        player.TogglePlayPauseCommand.Execute(null);
        clock.Tick();
        Assert.Equal("-" + TimeText.Format(120_000), player.RemainingText);
        Assert.Equal(player.RemainingText, player.CardTimeText);

        playback.Duration = 3_700_000;
        playback.Time = 100_000;
        clock.Tick();
        Assert.Equal("-" + TimeText.Format(3_600_000), player.RemainingText);
        Assert.Equal("-01:00:00", player.RemainingText);
        Assert.Equal(player.RemainingText, player.CardTimeText);
    }

    /// <summary>
    /// The card starts on the time still to play. Each toggle switches to the time already played, then back.
    /// </summary>
    [Fact]
    public void Card_time_toggles_between_elapsed_and_remaining()
    {
        using var playback = new FakePlaybackService { Duration = 120_000, Time = 70_000 };
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);

        player.TogglePlayPauseCommand.Execute(null);
        clock.Tick();
        Assert.Equal("-00:50", player.CardTimeText);

        player.ToggleCardTimeCommand.Execute(null);
        Assert.Equal("01:10", player.CardTimeText);

        playback.Time = 71_000;
        clock.Tick();
        Assert.Equal("01:11", player.CardTimeText);
        Assert.Equal("-00:49", player.RemainingText);

        player.ToggleCardTimeCommand.Execute(null);
        Assert.Equal("-00:49", player.CardTimeText);
    }

    /// <summary>
    /// A clock tick copies the port position into the transport text.
    /// </summary>
    [Fact]
    public void Clock_tick_updates_time_text()
    {
        using var playback = new FakePlaybackService { Duration = 3_600_000 };
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);

        player.TogglePlayPauseCommand.Execute(null);
        playback.Time = 61_000;
        clock.Tick();

        Assert.Equal("01:01", player.CurrentTimeText);
        Assert.Equal(TimeText.Format(3_600_000), player.DurationText);
        Assert.Equal(3_600_000, player.SeekMaximumMs);
    }

    /// <summary>
    /// An idle player has no duration, and the seek bar still has a range so its thumb rests at the start.
    /// </summary>
    [Fact]
    public void Seek_range_is_never_empty()
    {
        using var player = Create(new FakePlaybackService(), new ManualPlaybackClock());

        Assert.Equal(0, player.DurationMs);
        Assert.Equal(1, player.SeekMaximumMs);
    }

    /// <summary>
    /// Reaching the end raises one signal until playback starts again.
    /// </summary>
    [Fact]
    public void End_of_track_raises_one_signal()
    {
        using var playback = new FakePlaybackService { Duration = 5_000 };
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);
        var signals = 0;
        player.EndOfTrack += (_, _) => signals++;

        player.TogglePlayPauseCommand.Execute(null);
        playback.Time = 5_000;
        clock.Tick();
        clock.Tick();

        Assert.Equal(1, signals);

        player.TogglePlayPauseCommand.Execute(null);
        player.TogglePlayPauseCommand.Execute(null);
        playback.Time = 5_000;
        clock.Tick();
        Assert.Equal(2, signals);
    }

    /// <summary>
    /// Real engines clear IsPlaying before signaling end of stream, and may stop slightly before Duration.
    /// </summary>
    [Fact]
    public void Media_ended_raises_end_of_track_when_engine_stops_before_duration()
    {
        using var playback = new FakePlaybackService { Duration = 5_000, Time = 4_950 };
        var clock = new ManualPlaybackClock();
        using var player = Create(playback, clock);
        var signals = 0;
        player.EndOfTrack += (_, _) => signals++;

        player.TogglePlayPauseCommand.Execute(null);
        playback.SimulateEndOfMedia();
        Assert.Equal(1, signals);

        // Starting the next track resets the guard so its end raises another signal.
        player.TogglePlayPauseCommand.Execute(null);
        playback.SimulateEndOfMedia();
        Assert.Equal(2, signals);
    }

    /// <summary>
    /// Stop restores the operator volume and leaves the next item unstarted.
    /// </summary>
    [Fact]
    public async Task Stop_cancels_a_running_crossfade()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        using var player = Create(playback, new ManualPlaybackClock(), fade);
        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);

        player.StopCommand.Execute(null);
        clock.Tick();
        await transition;

        Assert.Contains("stop", playback.Calls);
        Assert.DoesNotContain(playback.Calls, call => call == "play:next.mp3");
        Assert.Equal(80, playback.Volume);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// Pause fades out, and the next press fades back in.
    /// </summary>
    [Fact]
    public async Task Pause_and_resume_fade_when_crossfade_is_on()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        var session = new PlaylistSession();
        session.AppendOnce(new Adoracion.Core.Media.MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = Adoracion.Core.Media.MediaType.Audio }, _ => 0);
        session.BeginPlayback(0);
        using var player = new PlayerViewModel(playback, new UnusedFilePicker(), new ImmediateScheduler(), new ManualPlaybackClock(), session, fade);
        playback.TogglePlayPause();

        var pausing = player.TogglePlayPauseCommand.ExecuteAsync(null);
        Finish(clock, pausing);
        await pausing;

        Assert.Contains("pause", playback.Calls);
        Assert.Equal(0, playback.Volume);

        var resuming = player.TogglePlayPauseCommand.ExecuteAsync(null);
        Finish(clock, resuming);
        await resuming;

        Assert.Contains("play", playback.Calls);
        Assert.Equal(80, playback.Volume);
        Assert.True(player.IsPlaying);
    }

    /// <summary>
    /// Stop fades out, then restores the slider volume on the stopped player.
    /// </summary>
    [Fact]
    public async Task Stop_fades_out_when_crossfade_is_on()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        using var player = Create(playback, new ManualPlaybackClock(), fade);
        playback.TogglePlayPause();

        var stopping = player.StopCommand.ExecuteAsync(null);
        Finish(clock, stopping);
        await stopping;

        var calls = playback.Calls.ToList();
        var stopAt = calls.IndexOf("stop");
        Assert.True(stopAt > 0);
        Assert.Equal("volume:0", calls.Take(stopAt).Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
        Assert.Equal(80, playback.Volume);
        Assert.False(player.IsPlaying);
    }

    /// <summary>
    /// Opening and closing the mini player does not call the playback port.
    /// </summary>
    [Fact]
    public void Mini_player_commands_do_not_call_playback()
    {
        using var playback = new FakePlaybackService();
        using var player = Create(playback, new ManualPlaybackClock());
        var calls = playback.Calls.Count;

        Assert.False(player.IsMiniPlayerOpen);
        player.ShowMiniPlayerCommand.Execute(null);
        Assert.True(player.IsMiniPlayerOpen);
        player.ShowOperatorCommand.Execute(null);
        Assert.False(player.IsMiniPlayerOpen);

        Assert.Equal(calls, playback.Calls.Count);
        Assert.DoesNotContain(playback.Calls, call => call is "play" or "pause" or "stop" || call.StartsWith("seek:", StringComparison.Ordinal));
    }

    /// <summary>
    /// The preview toggle only changes where the miniature is drawn.
    /// </summary>
    [Fact]
    public void Preview_toggle_does_not_call_playback()
    {
        using var playback = new FakePlaybackService();
        using var player = Create(playback, new ManualPlaybackClock());
        var calls = playback.Calls.Count;

        Assert.False(player.IsPreviewExpanded);
        player.TogglePreviewCommand.Execute(null);
        Assert.True(player.IsPreviewExpanded);
        player.TogglePreviewCommand.Execute(null);
        Assert.False(player.IsPreviewExpanded);

        Assert.Equal(calls, playback.Calls.Count);
    }

    /// <summary>
    /// Hiding the miniature follows the saved switch and closes the large preview.
    /// </summary>
    [Fact]
    public void Hiding_the_miniature_follows_the_saved_switch()
    {
        var store = new FakeSettingsStore();
        using var player = new PlayerViewModel(
            new FakePlaybackService(),
            new UnusedFilePicker(),
            new ImmediateScheduler(),
            new ManualPlaybackClock(),
            new PlaylistSession(),
            settings: store);

        Assert.True(player.ShowMiniature);
        Assert.True(player.ShowSmallPreview);
        player.TogglePreviewCommand.Execute(null);
        Assert.True(player.ShowLargePreview);

        store.SetSetting(SettingKeys.ShowMiniature, "false");
        Assert.False(player.ShowMiniature);
        Assert.False(player.IsPreviewExpanded);
        Assert.False(player.ShowSmallPreview);
        Assert.False(player.ShowLargePreview);

        store.SetSetting(SettingKeys.ShowMiniature, "true");
        Assert.True(player.ShowMiniature);
        Assert.True(player.ShowSmallPreview);
    }

    /// <summary>
    /// The transport view model source does not reference Avalonia.
    /// </summary>
    [Fact]
    public void View_model_does_not_reference_avalonia()
    {
        var root = FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "ViewModels", "PlayerViewModel.cs"));
        Assert.DoesNotContain("Avalonia", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// The operator bars read the playback port. They do not name an engine.
    /// </summary>
    [Fact]
    public void Music_bars_do_not_reference_an_engine()
    {
        var root = FindRepositoryRoot();
        var folder = Path.Combine(root, "src", "Adoracion.App", "ViewModels");
        foreach (var name in new[] { "PlayerViewModel.cs", "PlaylistViewModel.cs", "PlaylistItem.cs", "VisualizerBars.cs", "LevelMark.cs" })
        {
            var source = File.ReadAllText(Path.Combine(folder, name));
            Assert.DoesNotContain("LibVLCSharp", source, StringComparison.Ordinal);
            Assert.DoesNotContain("GStreamerPlayback", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Vortice", source, StringComparison.Ordinal);
            Assert.DoesNotContain("MediaFoundation", source, StringComparison.Ordinal);
        }
    }

    private static void Finish(ManualPlaybackClock clock, Task transition)
    {
        var guard = 0;
        while (!transition.IsCompleted && guard++ < 40)
            clock.Tick();
    }

    private static PlayerViewModel Create(FakePlaybackService playback, ManualPlaybackClock clock, Crossfade? crossfade = null) =>
        new(playback, new UnusedFilePicker(), new ImmediateScheduler(), clock, new PlaylistSession(), crossfade);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }

    private sealed class UnusedFilePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }
}
