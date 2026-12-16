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
using Adoracion.Core.Input;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The shortcut runner plays, seeks, and saves without a window.
/// </summary>
public class OperatorHotkeysTests
{
    /// <summary>
    /// Space, escape, the arrows, and the playlist keys each run once.
    /// Escape clears the search box when that box has the keyboard, and stops otherwise.
    /// </summary>
    [Fact]
    public async Task Each_shortcut_reaches_the_transport_or_the_library()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        using var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), clock, new PlaylistSession());
        var session = new PlaylistSession();
        session.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio });
        var prompt = new CountingPrompt();
        var playlist = new PlaylistViewModel(session, playback, new IdleDialogs(), store: new FakePlaylistStore(), prompt: prompt);
        var searchFocused = false;
        var focused = 0;
        var cleared = 0;
        var shown = 0;
        var hotkeys = new OperatorHotkeys(
            player,
            playlist,
            () => searchFocused,
            () => focused++,
            () => cleared++,
            () => shown++);

        Assert.False(await hotkeys.ApplyAsync(OperatorKey.F, OperatorModifiers.None));

        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Space, OperatorModifiers.None));
        Assert.True(player.IsPlaying);
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Space, OperatorModifiers.None));
        Assert.False(player.IsPlaying);

        searchFocused = true;
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Escape, OperatorModifiers.None));
        Assert.Equal(1, cleared);
        Assert.DoesNotContain("stop", playback.Calls);

        searchFocused = false;
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Escape, OperatorModifiers.None));
        Assert.Contains("stop", playback.Calls);

        Assert.True(await hotkeys.ApplyAsync(OperatorKey.F, OperatorModifiers.Control));
        Assert.Equal(1, focused);
        Assert.Equal(1, shown);

        player.Volume = 98;
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Up, OperatorModifiers.None));
        Assert.Equal(100, player.Volume);
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Up, OperatorModifiers.None));
        Assert.Equal(100, player.Volume);
        player.Volume = 3;
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Down, OperatorModifiers.None));
        Assert.Equal(0, player.Volume);

        playback.Duration = 8_000;
        playback.Time = 6_000;
        player.TogglePlayPauseCommand.Execute(null);
        clock.Tick();
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Right, OperatorModifiers.None));
        Assert.Equal(8_000, player.CurrentTimeMs);
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Left, OperatorModifiers.None));
        Assert.Equal(3_000, player.CurrentTimeMs);
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.Left, OperatorModifiers.None));
        Assert.Equal(0, player.CurrentTimeMs);

        Assert.True(await hotkeys.ApplyAsync(OperatorKey.S, OperatorModifiers.Control));
        Assert.True(await hotkeys.ApplyAsync(OperatorKey.O, OperatorModifiers.Control));
        Assert.Equal(2, prompt.Calls);
        Assert.Equal(3, shown);
    }

    private sealed class CountingPrompt : IPlaylistFilePrompt
    {
        public int Calls { get; private set; }

        public Task<bool> ShowAsync(PlaylistFileViewModel files)
        {
            Calls++;
            return Task.FromResult(false);
        }
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }
}
