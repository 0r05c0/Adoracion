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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Shell;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The system media session follows the transport. Tests use a fake port and do not open a window, combase, or a session bus.
/// </summary>
public class SystemMediaTests
{
    /// <summary>
    /// The null service accepts updates and never reports a command.
    /// </summary>
    [Fact]
    public void Null_service_ignores_publish_and_clear()
    {
        var service = new NullSystemMediaService();
        var raised = 0;
        service.CommandRequested += (_, _) => raised++;

        service.Publish(Snapshot(SystemPlaybackState.Playing, "Hymn"));
        service.Clear();

        Assert.Equal(0, raised);
    }

    /// <summary>
    /// An empty playlist is stopped and disables every control. Artist and album stay empty.
    /// </summary>
    [Fact]
    public void Empty_playlist_is_stopped_and_disables_every_control()
    {
        var recorded = new RecordingMedia();
        using var pair = Pair();
        var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());

        var snapshot = recorded.Updates[^1];

        Assert.Equal(SystemPlaybackState.Stopped, snapshot.State);
        Assert.Equal(string.Empty, snapshot.Title);
        Assert.False(snapshot.CanPlay);
        Assert.False(snapshot.CanPause);
        Assert.False(snapshot.CanStop);
        Assert.False(snapshot.CanGoNext);
        Assert.False(snapshot.CanGoPrevious);
        Assert.False(snapshot.CanSeek);
        Assert.Null(snapshot.Artist);
        Assert.Null(snapshot.Album);
        sync.Close();
    }

    /// <summary>
    /// Rows with nothing current enable play, next, and previous. The selected row is not now playing.
    /// </summary>
    [Fact]
    public void Rows_without_a_current_item_enable_play_next_and_previous()
    {
        var recorded = new RecordingMedia();
        using var pair = Pair();
        pair.Playlist.Add(Audio("Hymn"));
        var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());
        pair.Playlist.SelectedItem = pair.Playlist.Items[0];

        var snapshot = recorded.Updates[^1];

        Assert.Equal(SystemPlaybackState.Stopped, snapshot.State);
        Assert.Equal(string.Empty, snapshot.Title);
        Assert.True(snapshot.CanPlay);
        Assert.False(snapshot.CanPause);
        Assert.False(snapshot.CanStop);
        Assert.True(snapshot.CanGoNext);
        Assert.True(snapshot.CanGoPrevious);
        Assert.False(snapshot.CanSeek);
        Assert.Null(snapshot.Artist);
        Assert.Null(snapshot.Album);
        sync.Close();
    }

    /// <summary>
    /// Playing records Playing. A current audio row that is not running records Paused, and seek follows the duration.
    /// </summary>
    [Fact]
    public void Playing_and_paused_audio_publish_the_row()
    {
        var recorded = new RecordingMedia();
        using var pair = Pair();
        pair.Playback.Duration = 90_000;
        pair.Playlist.Add(Audio("Hymn"));
        var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());

        pair.Player.TogglePlayPauseCommand.Execute(null);

        var playing = recorded.Updates[^1];
        Assert.Equal(SystemPlaybackState.Playing, playing.State);
        Assert.Equal("Hymn", playing.Title);
        Assert.True(playing.CanPlay);
        Assert.True(playing.CanPause);
        Assert.True(playing.CanStop);
        Assert.True(playing.CanGoNext);
        Assert.True(playing.CanGoPrevious);
        Assert.True(playing.CanSeek);
        Assert.Null(playing.Artist);
        Assert.Null(playing.Album);
        Assert.Null(playing.ArtPath);

        pair.Player.TogglePlayPauseCommand.Execute(null);

        var paused = recorded.Updates[^1];
        Assert.Equal(SystemPlaybackState.Paused, paused.State);
        Assert.Equal("Hymn", paused.Title);
        Assert.True(paused.CanPlay);
        Assert.True(paused.CanPause);
        Assert.True(paused.CanStop);
        Assert.True(paused.CanSeek);

        pair.Player.StopCommand.Execute(null);

        var stopped = recorded.Updates[^1];
        Assert.Equal(SystemPlaybackState.Stopped, stopped.State);
        Assert.Equal(string.Empty, stopped.Title);
        Assert.False(stopped.CanStop);
        Assert.False(stopped.CanSeek);
        sync.Close();
    }

    /// <summary>
    /// A held image is stopped, keeps its title, and enables stop. Pause and seek stay off.
    /// </summary>
    [Fact]
    public async Task Held_image_is_stopped_and_keeps_its_title()
    {
        var path = TempImage();
        try
        {
            var recorded = new RecordingMedia();
            using var pair = Pair();
            var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());

            await pair.Playlist.PlayFromLibraryAsync(Image(path));

            var snapshot = recorded.Updates[^1];
            Assert.False(pair.Player.IsPlaying);
            Assert.Equal(SystemPlaybackState.Stopped, snapshot.State);
            Assert.Equal("Slide", snapshot.Title);
            Assert.Equal(path, snapshot.ArtPath);
            Assert.True(snapshot.CanPlay);
            Assert.False(snapshot.CanPause);
            Assert.True(snapshot.CanStop);
            Assert.True(snapshot.CanGoNext);
            Assert.True(snapshot.CanGoPrevious);
            Assert.False(snapshot.CanSeek);
            Assert.Null(snapshot.Artist);
            Assert.Null(snapshot.Album);
            sync.Close();
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Each shell command runs the matching transport command once. Play and pause no-op in the other state.
    /// Seek sets the playhead. Closing the operator window clears the session.
    /// </summary>
    [Fact]
    public void Commands_run_the_transport_once_and_closing_clears_the_session()
    {
        var recorded = new RecordingMedia();
        using var pair = Pair();
        pair.Playback.Duration = 90_000;
        pair.Playlist.Add(Audio("One"));
        pair.Playlist.Add(Audio("Two"));
        pair.Playlist.Add(Audio("Three"));
        var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());
        pair.Playlist.SelectedItem = pair.Playlist.Items[1];

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Play));
        Assert.True(pair.Player.IsPlaying);
        Assert.Equal("Two", recorded.Updates[^1].Title);

        var plays = Count(pair, "play");
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Play));
        Assert.Equal(plays, Count(pair, "play"));

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Pause));
        Assert.False(pair.Player.IsPlaying);
        Assert.Equal(SystemPlaybackState.Paused, recorded.Updates[^1].State);
        Assert.Single(pair.Playback.Calls, call => call == "pause");

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Play));
        Assert.True(pair.Player.IsPlaying);
        Assert.Single(pair.Playback.Calls, call => call == "play");

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Stop));
        Assert.False(pair.Player.IsPlaying);
        Assert.Single(pair.Playback.Calls, call => call == "stop");
        Assert.Equal(SystemPlaybackState.Stopped, recorded.Updates[^1].State);

        var pauses = Count(pair, "pause");
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Pause));
        Assert.Equal(pauses, Count(pair, "pause"));

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Toggle));
        Assert.True(pair.Player.IsPlaying);

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Seek, 12_000));
        Assert.Equal(12_000, pair.Player.CurrentTimeMs);

        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Stop));
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Seek, 4_000));
        Assert.Equal(12_000, pair.Player.CurrentTimeMs);

        pair.Playlist.SelectedItem = pair.Playlist.Items[1];
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Previous));
        Assert.Equal(0, pair.Session.SelectedIndex);
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Next));
        Assert.Equal(1, pair.Session.SelectedIndex);

        sync.Close();
        Assert.Equal(1, recorded.Clears);
    }

    /// <summary>
    /// A held image ignores seek.
    /// </summary>
    [Fact]
    public async Task Seek_on_a_held_image_does_not_move_the_playhead()
    {
        var path = TempImage();
        try
        {
            var recorded = new RecordingMedia();
            using var pair = Pair();
            var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());
            await pair.Playlist.PlayFromLibraryAsync(Image(path));

            var time = pair.Player.CurrentTimeMs;
            recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Seek, 4_000));

            Assert.Equal(time, pair.Player.CurrentTimeMs);
            sync.Close();
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A track change publishes immediately. A playing position inside the same second does not.
    /// </summary>
    [Fact]
    public void Pace_publishes_a_track_change_and_holds_a_playing_position()
    {
        var pace = new SystemMediaPace();
        var playing = Snapshot(SystemPlaybackState.Playing, "One", positionMs: 0, trackIndex: 1);

        Assert.True(pace.Accepts(playing, 0));
        Assert.False(pace.Accepts(Snapshot(SystemPlaybackState.Playing, "One", positionMs: 400, trackIndex: 1), 400));
        Assert.True(pace.Accepts(Snapshot(SystemPlaybackState.Playing, "Two", positionMs: 0, trackIndex: 2), 500));
        Assert.False(pace.Accepts(Snapshot(SystemPlaybackState.Playing, "Two", positionMs: 200, trackIndex: 2), 900));
        Assert.True(pace.Accepts(Snapshot(SystemPlaybackState.Playing, "Two", positionMs: 1_000, trackIndex: 2), 1_500));
        Assert.True(pace.Accepts(Snapshot(SystemPlaybackState.Paused, "Two", positionMs: 1_100, trackIndex: 2), 1_600));
    }

    /// <summary>
    /// Buttons 0, 1, 2, 6, and 7 map to play, pause, stop, next, and previous. The other shell buttons do not.
    /// </summary>
    [Fact]
    public void Smtc_decoder_maps_the_shell_buttons()
    {
        Assert.Equal(SystemMediaCommandKind.Play, SystemMediaButtons.Decode(0));
        Assert.Equal(SystemMediaCommandKind.Pause, SystemMediaButtons.Decode(1));
        Assert.Equal(SystemMediaCommandKind.Stop, SystemMediaButtons.Decode(2));
        Assert.Equal(SystemMediaCommandKind.Next, SystemMediaButtons.Decode(6));
        Assert.Equal(SystemMediaCommandKind.Previous, SystemMediaButtons.Decode(7));

        foreach (var button in new[] { 3, 4, 5, 8, 9 })
            Assert.Null(SystemMediaButtons.Decode(button));
    }

    /// <summary>
    /// Flyout art is PNG or JPEG and at most 1 MB.
    /// </summary>
    [Fact]
    public void Flyout_art_is_png_or_jpeg_and_at_most_one_megabyte()
    {
        Assert.True(WindowsSystemMediaService.AcceptsArt("slide.png", 100));
        Assert.True(WindowsSystemMediaService.AcceptsArt("slide.JPEG", 1024 * 1024));
        Assert.False(WindowsSystemMediaService.AcceptsArt("slide.png", (1024 * 1024) + 1));
        Assert.False(WindowsSystemMediaService.AcceptsArt("slide.bmp", 100));
        Assert.False(WindowsSystemMediaService.AcceptsArt("slide.gif", 100));
        Assert.False(WindowsSystemMediaService.AcceptsArt("hymn.mp3", 100));
    }

    /// <summary>
    /// The MPRIS map uses the player names, a microsecond length, and an artist array. Quit and Raise do nothing.
    /// </summary>
    [Fact]
    public void Mpris_map_uses_the_player_names_and_ignores_quit()
    {
        Assert.Equal("Playing", MprisMap.PlaybackStatus(SystemPlaybackState.Playing));
        Assert.Equal("Paused", MprisMap.PlaybackStatus(SystemPlaybackState.Paused));
        Assert.Equal("Stopped", MprisMap.PlaybackStatus(SystemPlaybackState.Stopped));
        Assert.Equal(5_000_000, MprisMap.Microseconds(5_000));
        Assert.Empty(MprisMap.Artists(null));
        Assert.Equal(new[] { "Choir" }, MprisMap.Artists("Choir"));
        Assert.False(MprisMap.CanQuit);
        Assert.Equal("org.mpris.MediaPlayer2.adoracion", MprisMap.BusName);
        Assert.Equal("/org/mpris/MediaPlayer2", MprisMap.ObjectPath);
        Assert.Null(MprisMap.Command("Quit"));
        Assert.Null(MprisMap.Command("Raise"));
        Assert.Equal(1_500, MprisMap.SeekMilliseconds(1_000, 500_000, 5_000));
        Assert.Equal(0, MprisMap.SeekMilliseconds(100, -1_000_000, 5_000));
        Assert.Equal(5_000, MprisMap.SeekMilliseconds(4_000, 2_000_000, 5_000));

        var extensions = MediaClassifier.ImageExtensions
            .Concat(MediaClassifier.AudioExtensions)
            .Concat(MediaClassifier.VideoExtensions);
        Assert.All(extensions, extension => Assert.Contains(extension, MprisMap.MimeByExtension));
        Assert.All(MprisMap.MimeTypes, mime => Assert.DoesNotContain('*', mime));
        Assert.Contains("audio/mpeg", MprisMap.MimeTypes);
        Assert.Contains("image/png", MprisMap.MimeTypes);
        Assert.Contains("video/mp4", MprisMap.MimeTypes);
        Assert.Null(MprisMap.DesktopEntry(null));
        Assert.Equal("org.adoracion.Adoracion", MprisMap.DesktopEntry("org.adoracion.Adoracion"));
    }

    /// <summary>
    /// A duration of zero ignores seek.
    /// </summary>
    [Fact]
    public void Seek_is_ignored_when_the_duration_is_zero()
    {
        var recorded = new RecordingMedia();
        using var pair = Pair();
        pair.Playback.Duration = 0;
        pair.Playlist.Add(Audio("One"));
        var sync = new SystemMediaSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());

        pair.Player.TogglePlayPauseCommand.Execute(null);
        recorded.Raise(new SystemMediaCommand(SystemMediaCommandKind.Seek, 5_000));

        Assert.Equal(0, pair.Player.DurationMs);
        Assert.Equal(0, pair.Player.CurrentTimeMs);
        sync.Close();
    }

    /// <summary>
    /// The Windows flyout label is Adoracion. The id has no spaces, and the shortcut file carries that label.
    /// </summary>
    [Fact]
    public void Windows_media_identity_names_the_flyout_adoracion()
    {
        Assert.Equal("Adoracion", WindowsMediaIdentity.DisplayName);
        Assert.Equal("Adoracion.Adoracion", WindowsMediaIdentity.AppUserModelId);
        Assert.DoesNotContain(' ', WindowsMediaIdentity.AppUserModelId);
        Assert.Equal(Path.Combine("Programs", "Adoracion.lnk"), WindowsMediaIdentity.ShortcutPath("Programs"));
        WindowsMediaIdentity.Stamp(0);
    }

    /// <summary>
    /// Publishing before the window is bound, and a missing session bus, do not throw.
    /// </summary>
    [Fact]
    public void Failed_activation_and_a_missing_bus_do_not_throw()
    {
        var windows = new WindowsSystemMediaService();
        windows.Publish(Snapshot(SystemPlaybackState.Playing, "Hymn"));
        windows.Clear();

        var linux = new LinuxSystemMediaService(address: null);
        linux.Publish(Snapshot(SystemPlaybackState.Stopped, string.Empty));
        linux.Clear();
    }

    private static int Count(OperatorPair pair, string call) =>
        pair.Playback.Calls.Count(item => item == call);

    private static SystemMediaSnapshot Snapshot(
        SystemPlaybackState state,
        string title,
        long positionMs = 0,
        int trackIndex = 1) =>
        new(
            state,
            title,
            positionMs,
            90_000,
            canPlay: true,
            canPause: true,
            canStop: true,
            canGoNext: true,
            canGoPrevious: true,
            canSeek: true,
            trackIndex: trackIndex);

    private static OperatorPair Pair()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, playback, new IdleDialogs());
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new TickOnceClock(), session);
        return new OperatorPair(player, playlist, playback, session);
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

    private sealed class OperatorPair : IDisposable
    {
        public OperatorPair(PlayerViewModel player, PlaylistViewModel playlist, FakePlaybackService playback, PlaylistSession session)
        {
            Player = player;
            Playlist = playlist;
            Playback = playback;
            Session = session;
        }

        public PlayerViewModel Player { get; }

        public PlaylistViewModel Playlist { get; }

        public FakePlaybackService Playback { get; }

        public PlaylistSession Session { get; }

        public void Dispose() => Player.Dispose();
    }

    private sealed class RecordingMedia : ISystemMediaService
    {
        public List<SystemMediaSnapshot> Updates { get; } = new();

        public int Clears { get; private set; }

        public event EventHandler<SystemMediaCommand>? CommandRequested;

        public void Publish(SystemMediaSnapshot snapshot) => Updates.Add(snapshot);

        public void Clear() => Clears++;

        public void Raise(SystemMediaCommand command) => CommandRequested?.Invoke(this, command);
    }

    private sealed class IdleDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    /// <summary>
    /// Runs the transport clock once when playback starts, so a test can read the duration without a timer.
    /// </summary>
    private sealed class TickOnceClock : IPlaybackClock
    {
        public void Start(Action tick) => tick();

        public void Stop()
        {
        }
    }
}
