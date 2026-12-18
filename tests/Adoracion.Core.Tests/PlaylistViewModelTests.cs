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

using System.Collections.Generic;
using System.Collections.Specialized;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Playlist selection, library play, reorder, remove, clear, and transport next.
/// </summary>
public class PlaylistViewModelTests
{
    /// <summary>
    /// Selecting a row does not start playback.
    /// </summary>
    [Fact]
    public void Selecting_a_row_does_not_play()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out _);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));

        viewModel.SelectRowCommand.Execute(viewModel.Items[1]);

        Assert.Empty(playback.Calls);
        Assert.True(viewModel.Items[1].IsSelected);
        Assert.False(viewModel.Items[1].IsCurrent);
    }

    /// <summary>
    /// Library play appends and interrupts, or jumps to an existing row.
    /// </summary>
    [Fact]
    public async Task Library_play_starts_the_row()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out var session);
        viewModel.Add(File("Holy"));

        await viewModel.PlayFromLibraryAsync(File("Worthy"));

        Assert.Equal(2, session.Items.Count);
        Assert.Contains("play:worthy.mp3", playback.Calls);
        Assert.True(viewModel.Items[1].IsCurrent);

        await viewModel.PlayFromLibraryAsync(File("Holy"));
        Assert.Equal(2, session.Items.Count);
        Assert.Contains("play:holy.mp3", playback.Calls);
        Assert.True(viewModel.Items[0].IsCurrent);
    }

    /// <summary>
    /// A video played from the playlist reaches the audience window, and stopping clears it.
    /// </summary>
    [Fact]
    public async Task Playing_a_video_shows_it_on_the_audience_window()
    {
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);
        var viewModel = Create(playback, out _);

        await viewModel.PlayFromLibraryAsync(new MediaFile { Name = "Sermon", FilePath = "sermon.mp4", Type = MediaType.Video });

        Assert.True(audience.IsVideoVisible);

        playback.Stop();
        Assert.False(audience.IsVideoVisible);
    }

    /// <summary>
    /// Next while shuffle is on and a row is playing starts that next file.
    /// </summary>
    [Fact]
    public async Task Shuffle_next_while_playing_starts_the_next_file()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out var session);
        session.SetShuffleEnabled(true, _ => 0);
        await viewModel.PlayFromLibraryAsync(File("Holy"));
        await viewModel.PlayFromLibraryAsync(File("Worthy"));
        await viewModel.PlayFromLibraryAsync(File("Amen"));
        var calls = playback.Calls.Count;

        await viewModel.PlayNextCommand.ExecuteAsync(null);

        Assert.NotEqual(-1, session.NowPlayingIndex);
        Assert.True(playback.Calls.Count > calls);
        Assert.StartsWith("play:", playback.Calls[^1]);
        Assert.DoesNotContain("stop", playback.Calls.Skip(calls));
    }

    /// <summary>
    /// Next while stopped does not call play.
    /// </summary>
    [Fact]
    public async Task Next_while_stopped_does_not_play()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out _);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.SelectRowCommand.Execute(viewModel.Items[0]);

        await viewModel.PlayNextCommand.ExecuteAsync(null);

        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Next and previous while paused advance and start playing the target row.
    /// </summary>
    [Fact]
    public async Task Next_and_previous_while_paused_start_playing()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out var session);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        await viewModel.PlayFromLibraryAsync(File("Holy"));
        playback.TogglePlayPause();
        Assert.False(playback.IsPlaying);

        await viewModel.PlayNextCommand.ExecuteAsync(null);

        Assert.Equal(1, session.NowPlayingIndex);
        Assert.True(playback.IsPlaying);
        Assert.Equal("play:worthy.mp3", playback.Calls[^1]);

        playback.TogglePlayPause();
        Assert.False(playback.IsPlaying);

        await viewModel.PlayPreviousCommand.ExecuteAsync(null);

        Assert.Equal(0, session.NowPlayingIndex);
        Assert.True(playback.IsPlaying);
        Assert.Equal("play:holy.mp3", playback.Calls[^1]);
    }

    /// <summary>
    /// A drop moves the row to the new index.
    /// </summary>
    [Fact]
    public void Drop_reorders_the_session()
    {
        var viewModel = Create(new FakePlaybackService(), out _);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.Add(File("Amen"));

        viewModel.Drop(0, 2);

        Assert.Equal(new[] { "Worthy", "Amen", "Holy" }, viewModel.Items.Select(item => item.Title).ToArray());
    }

    /// <summary>
    /// Remove drops the row. Clear asks first, and cancel leaves the rows in place.
    /// </summary>
    [Fact]
    public async Task Remove_and_clear_use_the_session()
    {
        var dialogs = new ScriptedDialogs(DialogOutcome.Cancel);
        var viewModel = Create(new FakePlaybackService(), out _, dialogs);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));

        viewModel.Remove(0);
        Assert.Equal(new[] { "Worthy" }, viewModel.Items.Select(item => item.Title).ToArray());

        await viewModel.ClearCommand.ExecuteAsync(null);
        Assert.Single(viewModel.Items);

        dialogs.Next = DialogOutcome.Accept;
        await viewModel.ClearCommand.ExecuteAsync(null);
        Assert.Empty(viewModel.Items);

        dialogs.Calls = 0;
        await viewModel.ClearCommand.ExecuteAsync(null);
        Assert.Equal(0, dialogs.Calls);
    }

    /// <summary>
    /// Clearing the list selection during a reload must not append the rows a second time.
    /// </summary>
    [Fact]
    public void Reload_does_not_duplicate_rows_when_selection_clears()
    {
        var viewModel = Create(new FakePlaybackService(), out var session);
        viewModel.Items.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Reset)
                viewModel.SelectedItem = null;
        };

        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));

        Assert.Equal(2, session.Items.Count);
        Assert.Equal(new[] { "Holy", "Worthy" }, viewModel.Items.Select(item => item.Title).ToArray());
        Assert.Equal(new[] { 1, 2 }, viewModel.Items.Select(item => item.Index).ToArray());
    }

    /// <summary>
    /// An audio row shows mm:ss. An hour or more shows hh:mm:ss. An image is left blank.
    /// </summary>
    [Fact]
    public async Task Playlist_duration_uses_minutes_and_adds_hours_when_needed()
    {
        var shortFile = TempMedia("short.mp3");
        var longFile = TempMedia("long.mp3");
        var image = TempMedia("cover.png");
        try
        {
            var probe = new FixedDuration();
            var viewModel = WithDurations(probe);
            viewModel.Add(new MediaFile { Name = "Short", FilePath = shortFile, Type = MediaType.Audio });
            await viewModel.DurationsReady;
            probe.Milliseconds = 3_600_000;
            viewModel.Add(new MediaFile { Name = "Long", FilePath = longFile, Type = MediaType.Audio });
            await viewModel.DurationsReady;
            viewModel.Add(new MediaFile { Name = "Cover", FilePath = image, Type = MediaType.Image });
            await viewModel.DurationsReady;

            Assert.Equal("01:01", viewModel.Items[0].DurationText);
            Assert.Equal("01:00:00", viewModel.Items[1].DurationText);
            Assert.Equal(string.Empty, viewModel.Items[2].DurationText);
            Assert.Equal(2, probe.Calls);
        }
        finally
        {
            System.IO.File.Delete(shortFile);
            System.IO.File.Delete(longFile);
            System.IO.File.Delete(image);
        }
    }

    /// <summary>
    /// A row that already has a duration is not probed again.
    /// </summary>
    [Fact]
    public async Task A_known_duration_is_kept()
    {
        var path = TempMedia("known.mp3");
        try
        {
            var probe = new FixedDuration();
            var viewModel = WithDurations(probe);
            viewModel.Add(new MediaFile { Name = "Known", FilePath = path, Type = MediaType.Audio, Duration = "03:12" });
            await viewModel.DurationsReady;

            Assert.Equal("03:12", viewModel.Items[0].DurationText);
            Assert.Equal(0, probe.Calls);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    /// <summary>
    /// The star adds a favorite, and a second click removes it. Playback does not start.
    /// </summary>
    [Fact]
    public void Star_toggle_adds_a_favorite_and_a_second_click_removes_it()
    {
        var playback = new FakePlaybackService();
        var store = new FakeFavoriteStore();
        var viewModel = WithFavorites(playback, store, out var session);
        viewModel.Add(File("Holy"));

        viewModel.ToggleFavoriteCommand.Execute(viewModel.Items[0]);
        Assert.True(viewModel.Items[0].IsFavorite);
        Assert.True(store.Contains(viewModel.Items[0].Path!));
        Assert.Empty(playback.Calls);
        Assert.Null(session.NowPlaying);
        Assert.Single(viewModel.Items);

        viewModel.ToggleFavoriteCommand.Execute(viewModel.Items[0]);
        Assert.False(viewModel.Items[0].IsFavorite);
        Assert.Empty(store.GetAll());
        Assert.Empty(playback.Calls);
    }

    /// <summary>
    /// Two rows of one path share one favorite.
    /// </summary>
    [Fact]
    public void Two_rows_of_the_same_path_share_one_star()
    {
        var session = new PlaylistSession();
        session.Insert(File("Holy"));
        session.Insert(File("Holy"));
        var store = new FakeFavoriteStore();
        var viewModel = new PlaylistViewModel(session, new FakePlaybackService(), new ScriptedDialogs(DialogOutcome.Accept), favorites: store);

        viewModel.ToggleFavoriteCommand.Execute(viewModel.Items[0]);

        Assert.True(viewModel.Items[0].IsFavorite);
        Assert.True(viewModel.Items[1].IsFavorite);
        Assert.Single(store.GetAll());
        Assert.Equal(2, session.Items.Count);
    }

    /// <summary>
    /// Removing a playlist row leaves the favorite in the store.
    /// </summary>
    [Fact]
    public void Removing_a_playlist_row_leaves_the_favorite()
    {
        var store = new FakeFavoriteStore();
        var viewModel = WithFavorites(new FakePlaybackService(), store, out _);
        var file = File("Holy");
        viewModel.Add(file);
        viewModel.ToggleFavoriteCommand.Execute(viewModel.Items[0]);

        viewModel.RemoveRowCommand.Execute(viewModel.Items[0]);

        Assert.Empty(viewModel.Items);
        Assert.True(store.Contains(file.FilePath!));
    }

    /// <summary>
    /// Crossfade on fades out before the next library item. Off starts that item at the current volume.
    /// </summary>
    [Fact]
    public async Task Crossfade_changes_the_next_library_play()
    {
        var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        var fade = new Crossfade(playback, settings, clock);
        var viewModel = new PlaylistViewModel(
            new PlaylistSession(), playback, new ScriptedDialogs(DialogOutcome.Accept), settings, crossfade: fade);

        await viewModel.PlayFromLibraryAsync(File("Holy"));
        Assert.Contains("play:holy.mp3", playback.Calls);
        Assert.DoesNotContain("volume:0", playback.Calls);

        viewModel.IsCrossfadeOn = true;
        var next = viewModel.PlayFromLibraryAsync(File("Worthy"));
        Finish(clock, next);
        await next;

        var calls = playback.Calls.ToList();
        var playAt = calls.IndexOf("play:worthy.mp3");
        Assert.True(playAt > 0);
        Assert.Equal("volume:0", calls.Take(playAt).Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
        Assert.Equal(80, playback.Volume);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// The end of a track fades the next row in when the switch is on.
    /// </summary>
    [Fact]
    public async Task Crossfade_on_fades_in_at_the_end_of_a_track()
    {
        var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        var viewModel = new PlaylistViewModel(
            new PlaylistSession(), playback, new ScriptedDialogs(DialogOutcome.Accept), settings, crossfade: fade);
        var first = viewModel.PlayFromLibraryAsync(File("Holy"));
        Finish(clock, first);
        await first;
        viewModel.Add(File("Worthy"));

        var end = viewModel.HandleEndOfTrackAsync();
        Finish(clock, end);
        await end;

        var calls = playback.Calls.ToList();
        var playAt = calls.LastIndexOf("play:worthy.mp3");
        Assert.True(playAt > 0);
        Assert.Equal("volume:0", calls.Take(playAt).Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
        Assert.Equal(80, playback.Volume);
    }

    /// <summary>
    /// The playing row shows the animated mark. Levels do not drive it. Another row keeps its index, and stop puts the index back.
    /// </summary>
    [Fact]
    public async Task Playing_row_shows_bars_and_stop_restores_the_index()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out var session);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));

        await viewModel.PlayFromLibraryAsync(File("Worthy"));

        Assert.False(viewModel.Items[0].ShowsBars);
        Assert.Equal(1, viewModel.Items[0].Index);
        Assert.True(viewModel.Items[1].ShowsBars);
        Assert.Equal(2, viewModel.Items[1].Index);

        var loud = new double[VisualizerBars.CardCount];
        loud[0] = 1;
        playback.SetVisualizerLevels(loud);

        Assert.True(viewModel.Items[1].ShowsBars);
        Assert.False(viewModel.Items[0].ShowsBars);
        Assert.Equal(1, viewModel.Items[0].Index);

        session.StopPlayback();
        playback.Stop();

        Assert.False(viewModel.Items[1].ShowsBars);
        Assert.Equal(2, viewModel.Items[1].Index);
    }

    /// <summary>
    /// Next and previous dissolve between pictures. The idle wallpaper stays covered.
    /// </summary>
    [Fact]
    public async Task Next_and_previous_fade_between_items()
    {
        var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var audience = new AudienceViewModel(playback, visuals: clock);
        audience.OutgoingHoldRequested += (_, _) => audience.ArmHold();
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(
            session,
            playback,
            new ScriptedDialogs(DialogOutcome.Accept),
            audience: audience,
            fileExists: _ => true);
        var first = TempMedia("one.png");
        var second = TempMedia("two.png");
        try
        {
            viewModel.Add(new MediaFile { Name = "One", FilePath = first, Type = MediaType.Image });
            viewModel.Add(new MediaFile { Name = "Two", FilePath = second, Type = MediaType.Image });
            viewModel.Add(new MediaFile { Name = "Sermon", FilePath = "sermon-a.mp4", Type = MediaType.Video });
            viewModel.Add(new MediaFile { Name = "Lesson", FilePath = "sermon-b.mp4", Type = MediaType.Video });

            await viewModel.PlayRowAsync(viewModel.Items[0]);
            FinishVisual(clock);
            await viewModel.PlayNextCommand.ExecuteAsync(null);
            Assert.Equal(first, audience.ImagePath);
            Assert.Equal(second, audience.IncomingImagePath);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.ImageOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.Equal(second, audience.ImagePath);
            await viewModel.PlayPreviousCommand.ExecuteAsync(null);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.ImageOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.Equal(first, audience.ImagePath);
            Assert.True(audience.CoversIdle);

            await viewModel.PlayRowAsync(viewModel.Items[2]);
            FinishVisual(clock);
            await viewModel.PlayNextCommand.ExecuteAsync(null);
            Assert.Equal(1, audience.VideoOpacity);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.VideoOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }

            Assert.True(audience.IsVideoVisible);
            Assert.True(audience.CoversIdle);
            await viewModel.PlayPreviousCommand.ExecuteAsync(null);
            while (clock.IsRunning)
            {
                Assert.Equal(1, audience.VideoOpacity);
                Assert.True(audience.CoversIdle);
                clock.Tick();
            }
        }
        finally
        {
            System.IO.File.Delete(first);
            System.IO.File.Delete(second);
        }
    }

    /// <summary>
    /// Append once ignores a duplicate from the library enqueue path.
    /// </summary>
    [Fact]
    public void Add_ignores_a_duplicate()
    {
        var viewModel = Create(new FakePlaybackService(), out var session);
        var file = File("Holy");
        viewModel.Add(file);
        viewModel.Add(file);

        Assert.Single(session.Items);
    }

    private static void FinishVisual(ManualPlaybackClock clock)
    {
        var guard = 0;
        while (clock.IsRunning && guard++ < 50)
            clock.Tick();

        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// The mini player title is the current row, and the selected row while nothing is current.
    /// </summary>
    [Fact]
    public void Mini_player_title_follows_the_current_row_then_the_selection()
    {
        var playback = new FakePlaybackService();
        var viewModel = Create(playback, out var session);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));

        Assert.Equal("2 tracks", viewModel.CountText);
        Assert.Equal(string.Empty, viewModel.NowPlayingTitle);

        viewModel.SelectRowCommand.Execute(viewModel.Items[0]);
        Assert.Equal("Holy", viewModel.NowPlayingTitle);

        session.BeginPlayback(1);
        viewModel.Refresh();
        viewModel.SelectRowCommand.Execute(viewModel.Items[0]);
        Assert.Equal("Worthy", viewModel.NowPlayingTitle);
        Assert.Equal("Holy", viewModel.SelectedItem!.Title);

        session.StopPlayback();
        viewModel.Refresh();
        Assert.Equal("Holy", viewModel.NowPlayingTitle);
        Assert.Equal("2 tracks", viewModel.CountText);

        viewModel.IsShuffleOn = true;
        Assert.True(session.ShuffleEnabled);
        viewModel.IsShuffleOn = false;
        Assert.False(session.ShuffleEnabled);
    }

    /// <summary>
    /// The track count uses the saved language.
    /// </summary>
    [Fact]
    public void Mini_player_count_uses_the_saved_language()
    {
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Language, "es");
        var translations = new Translations(settings, new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string> { ["Label_MiniPlayerCount"] = "{0} pistas" }
        });
        var viewModel = new PlaylistViewModel(
            new PlaylistSession(),
            new FakePlaybackService(),
            new ScriptedDialogs(DialogOutcome.Accept),
            settings,
            null,
            translations);
        viewModel.Add(File("Holy"));

        Assert.Equal("1 pistas", viewModel.CountText);
    }

    private static void Finish(ManualPlaybackClock clock, Task transition)
    {
        var guard = 0;
        while (!transition.IsCompleted && guard++ < 40)
            clock.Tick();
    }

    private static PlaylistViewModel Create(FakePlaybackService playback, out PlaylistSession session, ScriptedDialogs? dialogs = null)
    {
        session = new PlaylistSession();
        return new PlaylistViewModel(session, playback, dialogs ?? new ScriptedDialogs(DialogOutcome.Accept));
    }

    private static PlaylistViewModel WithFavorites(FakePlaybackService playback, FakeFavoriteStore store, out PlaylistSession session)
    {
        session = new PlaylistSession();
        return new PlaylistViewModel(session, playback, new ScriptedDialogs(DialogOutcome.Accept), favorites: store);
    }

    private static PlaylistViewModel WithDurations(FixedDuration probe) =>
        new(new PlaylistSession(), new FakePlaybackService(), new ScriptedDialogs(DialogOutcome.Accept),
            durations: new DurationReader(probe),
            scheduler: new ImmediateScheduler());

    private static string TempMedia(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + "-" + name);
        System.IO.File.WriteAllBytes(path, [0]);
        return path;
    }

    private sealed class FixedDuration : IDurationProbe
    {
        public long Milliseconds { get; set; } = 61_000;

        public int Calls { get; private set; }

        public Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<long?>(Milliseconds);
        }
    }

    private static MediaFile File(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private sealed class ScriptedDialogs : IDialogService
    {
        public ScriptedDialogs(DialogOutcome next) => Next = next;

        public DialogOutcome Next { get; set; }

        public int Calls { get; set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title)
        {
            Calls++;
            return Task.FromResult(Next);
        }

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(Next);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(Next);
    }
}
