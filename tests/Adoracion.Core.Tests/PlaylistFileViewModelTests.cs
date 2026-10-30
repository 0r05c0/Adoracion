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

using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Input;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Save, overwrite, open, and delete use the fake store and the fake dialog.
/// </summary>
public class PlaylistFileViewModelTests
{
    /// <summary>
    /// A new name saves without asking. An existing name asks, and cancel keeps the stored items.
    /// </summary>
    [Fact]
    public async Task Save_new_and_overwrite_confirm_or_cancel()
    {
        var store = new FakePlaylistStore();
        var session = Session("Holy", "Worthy");
        var dialogs = new ScriptedDialogs(DialogOutcome.Accept);
        var files = new PlaylistFileViewModel(session, store, dialogs, () => { });

        files.Name = "Sunday";
        await files.SaveCommand.ExecuteAsync(null);
        Assert.Equal(0, dialogs.Calls);
        Assert.Equal(new[] { "Holy", "Worthy" }, Names(store.Load("Sunday")));

        session.Clear();
        session.Insert(Item("Amen"));
        dialogs.Next = DialogOutcome.Cancel;
        files.Name = "Sunday";
        await files.SaveCommand.ExecuteAsync(null);
        Assert.Equal(1, dialogs.Calls);
        Assert.Equal(new[] { "Holy", "Worthy" }, Names(store.Load("Sunday")));

        dialogs.Next = DialogOutcome.Accept;
        await files.SaveCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "Amen" }, Names(store.Load("Sunday")));
    }

    /// <summary>
    /// Open loads the stored order. Delete removes the name. Ctrl+S and Ctrl+O run those commands.
    /// </summary>
    [Fact]
    public async Task Open_keeps_order_and_delete_removes_the_name()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday", new[] { Item("Holy"), Item("Worthy") });
        store.Save("Choir", new[] { Item("Amen") });
        var session = new PlaylistSession();
        var panel = new PlaylistViewModel(session, new FakePlaybackService(), new ScriptedDialogs(DialogOutcome.Dismiss));
        var files = new PlaylistFileViewModel(session, store, new ScriptedDialogs(DialogOutcome.Accept), panel.Refresh);
        files.SelectedName = "Sunday";

        await files.ApplyHotkeyAsync(OperatorKey.O, OperatorModifiers.Control);

        Assert.Equal(new[] { "Holy", "Worthy" }, session.Items.Select(entry => entry.File.Name).ToArray());
        Assert.Equal(new[] { "Holy", "Worthy" }, panel.Items.Select(item => item.Title).ToArray());

        files.SelectedName = "Choir";
        files.DeleteCommand.Execute(null);
        Assert.DoesNotContain("Choir", files.Names);
        Assert.DoesNotContain("Choir", store.ListNames());

        files.Name = "Evening";
        session.Clear();
        session.Insert(Item("Amen"));
        panel.Refresh();
        Assert.True(await files.ApplyHotkeyAsync(OperatorKey.S, OperatorModifiers.Control));
        Assert.Equal(new[] { "Amen" }, Names(store.Load("Evening")));
    }

    private static PlaylistSession Session(params string[] names)
    {
        var session = new PlaylistSession();
        foreach (var name in names)
            session.Insert(Item(name));

        return session;
    }

    private static MediaFile Item(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static string?[] Names(System.Collections.Generic.IReadOnlyList<MediaFile> items) =>
        items.Select(item => item.Name).ToArray();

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
