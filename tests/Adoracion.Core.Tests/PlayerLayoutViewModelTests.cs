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

using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Mute, playlist transport, crossfade, shuffle, and the save and open buttons added with the player layout.
/// </summary>
public class PlayerLayoutViewModelTests
{
    /// <summary>
    /// Mute remembers the volume and unmute restores it.
    /// </summary>
    [Fact]
    public void Mute_restores_the_volume()
    {
        using var player = new PlayerViewModel(
            new FakePlaybackService(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        player.Volume = 40;

        player.ToggleMuteCommand.Execute(null);
        Assert.True(player.IsMuted);
        Assert.Equal(0, player.Volume);

        player.ToggleMuteCommand.Execute(null);
        Assert.False(player.IsMuted);
        Assert.Equal(40, player.Volume);
    }

    /// <summary>
    /// Previous and next move the session and play the new row.
    /// </summary>
    [Fact]
    public async Task Previous_and_next_play_the_moved_row()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, playback, new ScriptedDialogs(DialogOutcome.Accept));
        playlist.Add(File("Holy"));
        playlist.Add(File("Worthy"));
        await playlist.PlayFromLibraryAsync(File("Holy"));

        await playlist.PlayNextCommand.ExecuteAsync(null);
        Assert.Equal(1, session.NowPlayingIndex);
        Assert.Contains("play:worthy.mp3", playback.Calls);

        await playlist.PlayPreviousCommand.ExecuteAsync(null);
        Assert.Equal(0, session.NowPlayingIndex);
        Assert.Contains("play:holy.mp3", playback.Calls);
    }

    /// <summary>
    /// Crossfade writes the setting. Shuffle sets the session flag.
    /// </summary>
    [Fact]
    public void Crossfade_and_shuffle_are_stored()
    {
        var settings = new FakeSettingsStore();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, new FakePlaybackService(), new ScriptedDialogs(DialogOutcome.Accept), settings);

        playlist.IsCrossfadeOn = true;
        playlist.IsShuffleOn = true;

        Assert.Equal("true", settings.GetSetting(SettingKeys.Crossfade, "false"));
        Assert.True(session.ShuffleEnabled);
    }

    /// <summary>
    /// Save opens the dialog for the current rows. Open replaces those rows from the dialog.
    /// </summary>
    [Fact]
    public async Task Save_and_open_use_the_dialog()
    {
        var dialogs = new ScriptedDialogs(DialogOutcome.Accept);
        var store = new FakePlaylistStore();
        store.Save("Sunday", new[] { File("Kept") });
        var session = new PlaylistSession();
        var prompt = new RecordingPrompt();
        var playlist = new PlaylistViewModel(session, new FakePlaybackService(), dialogs, store: store, prompt: prompt);
        playlist.Add(File("Draft"));

        await playlist.SavePlaylistCommand.ExecuteAsync(null);
        Assert.Equal(0, dialogs.Calls);
        Assert.True(prompt.Last?.IsSaveMode);
        Assert.Equal("Draft", prompt.Last!.Preview[0].Title);
        prompt.Last.Name = "Evening";
        Assert.True(await prompt.Last.AcceptAsync());
        Assert.Equal("Draft", store.Load("Evening")[0].Name);

        prompt.Edit = files =>
        {
            files.SelectedName = "Evening";
            return files.AcceptAsync();
        };
        await playlist.OpenPlaylistCommand.ExecuteAsync(null);
        Assert.Equal("Draft", playlist.Items[0].Title);
    }

    private static MediaFile File(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(System.Action tick)
        {
        }

        public void Stop()
        {
        }
    }

    private sealed class ScriptedDialogs : IDialogService
    {
        public ScriptedDialogs(DialogOutcome next) => Next = next;

        public DialogOutcome Next { get; }

        public int Calls { get; private set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title)
        {
            Calls++;
            return Task.FromResult(Next);
        }

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(Next);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(Next);
    }

    private sealed class RecordingPrompt : IPlaylistFilePrompt
    {
        public PlaylistFileViewModel? Last { get; private set; }

        public Func<PlaylistFileViewModel, Task<bool>>? Edit { get; set; }

        public Task<bool> ShowAsync(PlaylistFileViewModel files)
        {
            Last = files;
            return Edit is null ? Task.FromResult(false) : Edit(files);
        }
    }
}
