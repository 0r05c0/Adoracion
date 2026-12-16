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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;

namespace Adoracion.UITests;

/// <summary>
/// The operator window and the audience window run the same shortcuts.
/// </summary>
public class HotkeyWindowTests
{
    /// <summary>
    /// A key on either window changes the shared transport. The search box keeps Space, and Escape leaves that box.
    /// </summary>
    [AvaloniaFact]
    public void Both_windows_run_the_same_shortcuts()
    {
        var playback = new RecordingPlayback();
        var saved = new PlaylistSession();
        saved.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio });
        var prompt = new CountingPrompt();
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var playlist = new PlaylistViewModel(saved, playback, new IdleDialogs(), store: new MemoryPlaylists(), prompt: prompt);
        var main = new MainWindow { DataContext = player, Width = 1100, Height = 720 };
        var media = new MediaWindow { DataContext = new AudienceViewModel(), Width = 800, Height = 600 };
        var hotkeys = new OperatorHotkeys(
            player,
            playlist,
            () => main.LibrarySearchHasFocus,
            main.FocusLibrarySearch,
            main.ClearLibrarySearchFocus,
            main.Activate);
        main.UseHotkeys(hotkeys);
        media.UseHotkeys(hotkeys);
        main.Show();
        media.Show();

        Press(main, Key.Up);
        Assert.Equal(85, player.Volume);
        Press(media, Key.Down);
        Assert.Equal(80, player.Volume);

        Press(main, Key.Space);
        Assert.True(player.IsPlaying);
        Assert.Equal(60_000L, player.DurationMs);

        Press(main, Key.Right);
        Assert.Equal(5_000L, player.CurrentTimeMs);
        Press(media, Key.Left);
        Assert.Equal(0L, player.CurrentTimeMs);

        Press(media, Key.Space);
        Assert.False(player.IsPlaying);

        Press(media, Key.F, RawInputModifiers.Control);
        var search = main.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "LibrarySearch");
        Assert.True(search.IsFocused);

        var volume = player.Volume;
        var time = player.CurrentTimeMs;
        Press(main, Key.Space);
        Press(main, Key.Up);
        Press(main, Key.Left);
        Press(main, Key.Right);
        Assert.False(player.IsPlaying);
        Assert.Equal(volume, player.Volume);
        Assert.Equal(time, player.CurrentTimeMs);

        var rows = main.GetVisualDescendants().OfType<ListBox>().Single(candidate => candidate.Name == "LibraryRows");
        Press(main, Key.Escape);
        Assert.True(rows.IsFocused);
        Assert.Equal(0, playback.Stops);

        Press(media, Key.F, RawInputModifiers.Control);
        Assert.True(search.IsFocused);
        rows.IsVisible = false;
        var empty = main.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "LibraryEmpty");
        Press(media, Key.Escape);
        Assert.True(empty.IsFocused);
        Assert.Equal(0, playback.Stops);

        Press(main, Key.Escape);
        Assert.Equal(1, playback.Stops);
        Press(media, Key.Escape);
        Assert.Equal(2, playback.Stops);

        Press(main, Key.S, RawInputModifiers.Control);
        Press(media, Key.O, RawInputModifiers.Control);
        Assert.Equal(2, prompt.Calls);

        main.Close();
        media.Shutdown();
    }

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, default, "");
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
    }

    private sealed class RecordingPlayback : IPlaybackService
    {
        public bool IsPlaying { get; private set; }

        public int Stops { get; private set; }

        private long _time;

        public event EventHandler? PlaybackStateChanged;

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
            IsPlaying = !IsPlaying;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Stop()
        {
            Stops++;
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => _time;

        public void SetTime(long time) => _time = time;

        public long GetDuration() => 60_000;

        public void Dispose()
        {
        }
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

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(Action tick) => tick();

        public void Stop()
        {
        }
    }

    private sealed class MemoryPlaylists : IPlaylistStore
    {
        public void Save(string name, IReadOnlyList<MediaFile> items)
        {
        }

        public IReadOnlyList<string> ListNames() => [];

        public IReadOnlyList<MediaFile> Load(string name) => [];

        public void Delete(string name)
        {
        }

        public bool Exists(string name) => false;
    }
}
