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

using System.Collections.Specialized;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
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

    private static PlaylistViewModel Create(FakePlaybackService playback, out PlaylistSession session, ScriptedDialogs? dialogs = null)
    {
        session = new PlaylistSession();
        return new PlaylistViewModel(session, playback, dialogs ?? new ScriptedDialogs(DialogOutcome.Accept));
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
