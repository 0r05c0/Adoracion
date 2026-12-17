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
using Adoracion.Core.Input;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Save blocks a taken name. Open keeps order, writes preview removals, and delete asks first.
/// </summary>
public class PlaylistFileViewModelTests
{
    /// <summary>
    /// A new name saves the preview. A taken name, including a different case, does not ask and does not write.
    /// </summary>
    [Fact]
    public async Task Save_stores_a_new_name_and_blocks_a_duplicate()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday", new[] { Item("Kept") });
        var dialogs = new ScriptedDialogs(DialogOutcome.Accept);
        var files = new PlaylistFileViewModel(store, dialogs);
        files.BeginSave(new[] { Item("Holy"), Item("Worthy") });

        Assert.False(files.CanAccept);
        files.Name = "  ";
        Assert.False(files.CanAccept);
        Assert.False(files.NameTaken);

        files.Name = "Evening";
        Assert.True(files.CanAccept);
        Assert.True(await files.AcceptAsync());
        Assert.Equal(0, dialogs.Calls);
        Assert.Equal(new[] { "Holy", "Worthy" }, Names(store.Load("Evening")));

        files.BeginSave(new[] { Item("Amen") });
        files.Name = "sunday";
        Assert.True(files.NameTaken);
        Assert.False(files.CanAccept);
        Assert.False(await files.AcceptAsync());
        Assert.Equal(0, dialogs.Calls);
        Assert.Equal("Kept", store.Load("Sunday")[0].Name);
    }

    /// <summary>
    /// Dropping a save preview row changes the stored list and leaves the live playlist alone.
    /// </summary>
    [Fact]
    public async Task Save_preview_removal_does_not_change_the_session()
    {
        var store = new FakePlaylistStore();
        var session = new PlaylistSession();
        session.Insert(Item("Holy"));
        session.Insert(Item("Worthy"));
        var playback = new FakePlaybackService();
        var prompt = new ScriptedPrompt
        {
            Edit = async files =>
            {
                await files.RemovePreviewCommand.ExecuteAsync(files.Preview[0]);
                files.Name = "Evening";
                return await files.AcceptAsync();
            }
        };
        var playlist = new PlaylistViewModel(session, playback, new ScriptedDialogs(DialogOutcome.Accept), store: store, prompt: prompt);

        await playlist.SavePlaylistCommand.ExecuteAsync(null);

        Assert.Equal(1, prompt.Calls);
        Assert.Equal(new[] { "Worthy" }, Names(store.Load("Evening")));
        Assert.Equal(new[] { "Holy", "Worthy" }, session.Items.Select(entry => entry.File.Name).ToArray());
        Assert.Empty(playback.Calls);
    }

    /// <summary>
    /// Cancel writes nothing. A later save of that same dialog still stores the name.
    /// </summary>
    [Fact]
    public async Task Cancel_writes_nothing_and_a_later_save_still_stores()
    {
        var store = new FakePlaylistStore();
        var files = new PlaylistFileViewModel(store, new ScriptedDialogs(DialogOutcome.Accept));
        files.BeginSave(new[] { Item("Holy") });
        files.Name = "Evening";
        bool? result = null;
        files.Completed += accepted => result = accepted;

        files.CancelCommand.Execute(null);
        files.CancelCommand.Execute(null);

        Assert.False(result);
        Assert.False(store.Exists("Evening"));

        files.BeginSave(new[] { Item("Holy") });
        files.Name = "Evening";
        Assert.True(await files.AcceptAsync());
        Assert.Equal(new[] { "Holy" }, Names(store.Load("Evening")));
    }

    /// <summary>
    /// An empty playlist does not open the save dialog. Ctrl+S still counts as handled.
    /// </summary>
    [Fact]
    public async Task Save_of_an_empty_playlist_does_not_open()
    {
        var prompt = new ScriptedPrompt();
        var playlist = new PlaylistViewModel(
            new PlaylistSession(),
            new FakePlaybackService(),
            new ScriptedDialogs(DialogOutcome.Accept),
            store: new FakePlaylistStore(),
            prompt: prompt);

        Assert.True(await playlist.ApplyHotkeyAsync(OperatorKey.S, OperatorModifiers.Control));
        Assert.Equal(0, prompt.Calls);
    }

    /// <summary>
    /// Open loads the preview order, writes a removal at once, and replaces the playlist when accepted.
    /// </summary>
    [Fact]
    public async Task Open_keeps_order_persists_a_removal_and_marks_a_missing_file()
    {
        var store = new FakePlaylistStore();
        var present = Path.GetTempFileName();
        try
        {
            store.Save("Sunday", new[] { Item("Holy", present), Item("Worthy", "missing.mp3"), Item("Amen", "amen.mp3") });
            var session = new PlaylistSession();
            session.Insert(Item("Old"));
            var playback = new FakePlaybackService();
            await playback.PlayAsync(present);
            var prompt = new ScriptedPrompt
            {
                Edit = async files =>
                {
                    files.FilterText = "sun";
                    Assert.Equal(new[] { "Sunday" }, files.FilteredNames.ToArray());
                    files.SelectedName = "Sunday";
                    Assert.Equal(new[] { "Holy", "Worthy", "Amen" }, files.Preview.Select(row => row.Title).ToArray());
                    await files.RemovePreviewCommand.ExecuteAsync(files.Preview[2]);
                    Assert.Equal(new[] { "Holy", "Worthy" }, Names(store.Load("Sunday")));
                    return await files.AcceptAsync();
                }
            };
            var playlist = new PlaylistViewModel(
                session,
                playback,
                new ScriptedDialogs(DialogOutcome.Accept),
                store: store,
                prompt: prompt,
                fileExists: path => path == present);

            Assert.True(await playlist.ApplyHotkeyAsync(OperatorKey.O, OperatorModifiers.Control));

            Assert.Equal(new[] { "Holy", "Worthy" }, playlist.Items.Select(item => item.Title).ToArray());
            Assert.False(playlist.Items[0].IsMissing);
            Assert.True(playlist.Items[1].IsMissing);
            Assert.Equal(-1, session.NowPlayingIndex);
            Assert.Contains("stop", playback.Calls);
        }
        finally
        {
            File.Delete(present);
        }
    }

    /// <summary>
    /// The last open preview row deletes the playlist. Delete asks, and cancel keeps the name.
    /// </summary>
    [Fact]
    public async Task Open_delete_asks_and_the_last_row_removes_the_playlist()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday", new[] { Item("Holy") });
        store.Save("Choir", new[] { Item("Amen"), Item("Worthy") });
        var dialogs = new ScriptedDialogs(DialogOutcome.Cancel);
        var files = new PlaylistFileViewModel(store, dialogs);
        files.BeginOpen();
        files.SelectedName = "Choir";

        await files.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(1, dialogs.Calls);
        Assert.Contains("Choir", files.Names);
        Assert.Contains("Choir", store.ListNames());
        Assert.Equal("Are you sure you want to delete the playlist 'Choir'?", dialogs.LastMessage);

        dialogs.Next = DialogOutcome.Accept;
        await files.DeleteCommand.ExecuteAsync(null);
        Assert.DoesNotContain("Choir", files.Names);
        Assert.DoesNotContain("Choir", store.ListNames());
        Assert.Empty(files.Preview);
        Assert.False(files.CanAccept);

        files.SelectedName = "Sunday";
        await files.RemovePreviewCommand.ExecuteAsync(files.Preview[0]);
        Assert.DoesNotContain("Sunday", store.ListNames());
        Assert.Null(files.SelectedName);
        Assert.False(await files.AcceptAsync());
    }

    /// <summary>
    /// A store failure shows an error and leaves the dialog open.
    /// </summary>
    [Fact]
    public async Task Save_and_delete_failures_show_an_error()
    {
        var store = new GuardedStore();
        store.Inner.Save("Sunday", new[] { Item("Holy") });
        var dialogs = new ScriptedDialogs(DialogOutcome.Accept);
        var files = new PlaylistFileViewModel(store, dialogs);
        var closed = false;
        files.Completed += _ => closed = true;
        files.BeginSave(new[] { Item("Amen") });
        files.Name = "Evening";
        store.FailSave = true;

        Assert.False(await files.AcceptAsync());
        Assert.False(closed);
        Assert.Equal("Failed to save playlist to database.", dialogs.LastError);
        Assert.False(store.Inner.Exists("Evening"));

        files.BeginOpen();
        files.SelectedName = "Sunday";
        store.FailDelete = true;
        await files.DeleteCommand.ExecuteAsync(null);
        Assert.Equal("Failed to delete playlist.", dialogs.LastError);
        Assert.Contains("Sunday", store.ListNames());
    }

    /// <summary>
    /// Dismissing open leaves the current playlist in place.
    /// </summary>
    [Fact]
    public async Task Open_cancel_keeps_the_session()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday", new[] { Item("Holy") });
        var session = new PlaylistSession();
        session.Insert(Item("Old"));
        var prompt = new ScriptedPrompt { Edit = _ => Task.FromResult(false) };
        var playlist = new PlaylistViewModel(session, new FakePlaybackService(), new ScriptedDialogs(DialogOutcome.Dismiss), store: store, prompt: prompt);

        await playlist.OpenPlaylistCommand.ExecuteAsync(null);

        Assert.Equal("Old", playlist.Items[0].Title);
    }

    private static MediaFile Item(string name, string? path = null) => new()
    {
        Name = name,
        FilePath = path ?? name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static string?[] Names(IReadOnlyList<MediaFile> items) =>
        items.Select(item => item.Name).ToArray();

    private sealed class ScriptedDialogs : IDialogService
    {
        public ScriptedDialogs(DialogOutcome next) => Next = next;

        public DialogOutcome Next { get; set; }

        public int Calls { get; private set; }

        public string? LastMessage { get; private set; }

        public string? LastError { get; private set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title)
        {
            Calls++;
            LastMessage = message;
            return Task.FromResult(Next);
        }

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(Next);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title)
        {
            LastError = message;
            return Task.FromResult(Next);
        }
    }

    private sealed class ScriptedPrompt : IPlaylistFilePrompt
    {
        public int Calls { get; private set; }

        public Func<PlaylistFileViewModel, Task<bool>>? Edit { get; init; }

        public async Task<bool> ShowAsync(PlaylistFileViewModel files)
        {
            Calls++;
            return Edit is not null && await Edit(files);
        }
    }

    private sealed class GuardedStore : IPlaylistStore
    {
        public FakePlaylistStore Inner { get; } = new();

        public bool FailSave { get; set; }

        public bool FailDelete { get; set; }

        public void Save(string name, IReadOnlyList<MediaFile> items)
        {
            if (FailSave)
                throw new InvalidOperationException("disk");

            Inner.Save(name, items);
        }

        public IReadOnlyList<string> ListNames() => Inner.ListNames();

        public IReadOnlyList<MediaFile> Load(string name) => Inner.Load(name);

        public void Delete(string name)
        {
            if (FailDelete)
                throw new InvalidOperationException("disk");

            Inner.Delete(name);
        }

        public bool Exists(string name) => Inner.Exists(name);
    }
}
