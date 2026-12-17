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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.UITests;

/// <summary>
/// The save and open dialog is built from the theme parts.
/// </summary>
public class PlaylistFileDialogTests
{
    /// <summary>
    /// Save shows the name box. Open shows the selector. Both keep the preview and the buttons.
    /// </summary>
    [AvaloniaFact]
    public void Save_and_open_expose_their_parts()
    {
        var files = new PlaylistFileViewModel(new MemoryPlaylists(), new IdleDialog());
        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        Assert.True(Find<TextBox>(window, "PART_Name").IsVisible);
        Assert.False(Find<ComboBox>(window, "PART_Selector").IsEffectivelyVisible);
        foreach (var part in new[] { "PART_Title", "PART_Close", "PART_NameLabel", "PART_ClearName", "PART_Duplicate", "PART_ItemsLabel", "PART_Preview", "PART_Cancel", "PART_Accept", "PART_Delete" })
            Assert.Contains(part, Names(window));

        window.Close();

        files.BeginOpen();
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        Assert.False(Find<TextBox>(window, "PART_Name").IsEffectivelyVisible);
        Assert.True(Find<ComboBox>(window, "PART_Selector").IsVisible);
        window.Close();
    }

    /// <summary>
    /// Typing in the open list narrows the names. A taken save name marks the box.
    /// </summary>
    [AvaloniaFact]
    public void Open_filter_and_duplicate_name_reach_the_controls()
    {
        var store = new MemoryPlaylists();
        store.Save("Sunday", new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        store.Save("Choir", new[] { new MediaFile { Name = "Amen", FilePath = "amen.mp3", Type = MediaType.Audio } });
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginOpen();
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        var combo = Find<ComboBox>(window, "PART_Selector");
        combo.Text = "sun";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "Sunday" }, files.FilteredNames.ToArray());
        window.Close();

        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        var accept = Find<Button>(window, "PART_Accept");
        Assert.False(accept.IsEnabled);
        files.Name = "Evening";
        Assert.True(accept.IsEnabled);
        files.Name = "sunday";
        var name = Find<TextBox>(window, "PART_Name");
        Assert.Contains("duplicate", name.Classes);
        Assert.False(files.CanAccept);
        Assert.False(accept.IsEnabled);
        window.Close();
    }

    /// <summary>
    /// Typing a saved name, then changing it, narrows the open list and keeps accepting keystrokes.
    /// </summary>
    [AvaloniaFact]
    public void Typing_a_playlist_name_filters_and_returns()
    {
        var store = new MemoryPlaylists();
        store.Save("Sunday", new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        store.Save("Choir", new[] { new MediaFile { Name = "Amen", FilePath = "amen.mp3", Type = MediaType.Audio } });
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        var name = Find<TextBox>(window, "PART_Name");
        name.Focus();
        foreach (var letter in "Evening")
        {
            window.KeyTextInput(letter.ToString());
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal("Evening", files.Name);
        Assert.Equal("Evening", name.Text);
        Assert.True(files.CanAccept);
        window.Close();

        files.BeginOpen();
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        var combo = Find<ComboBox>(window, "PART_Selector");
        combo.Focus();
        combo.IsDropDownOpen = true;
        var editor = combo.GetVisualDescendants().OfType<TextBox>().First();
        editor.Focus();
        foreach (var prefix in new[] { "S", "Su", "Sun", "Sund", "Sunda", "Sunday", "Sunda" })
        {
            editor.Text = prefix;
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal("Sunda", editor.Text);
        Assert.Equal("Sunda", files.FilterText);
        Assert.Equal(new[] { "Sunday" }, files.FilteredNames.ToArray());
        Assert.Null(files.SelectedName);
        editor.Text = "Sunday";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Sunday", files.SelectedName);
        Assert.Equal(new[] { "Holy" }, files.Preview.Select(row => row.Title).ToArray());
        window.Close();
    }

    /// <summary>
    /// A click on the open field shows the saved names, a second click closes that list, and a row selects the playlist.
    /// </summary>
    [AvaloniaFact]
    public void Clicking_the_playlist_selector_opens_selects_and_closes()
    {
        var store = new MemoryPlaylists();
        store.Save("Sunday", new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        store.Save("Choir", new[] { new MediaFile { Name = "Amen", FilePath = "amen.mp3", Type = MediaType.Audio } });
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginOpen();
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        var combo = Find<ComboBox>(window, "PART_Selector");
        Click(window, combo);
        Assert.True(combo.IsDropDownOpen);
        Assert.Equal(new[] { "Choir", "Sunday" }, files.FilteredNames.ToArray());

        Click(window, combo);
        Assert.False(combo.IsDropDownOpen);

        Click(window, combo);
        Assert.True(combo.IsDropDownOpen);
        var sunday = window.GetVisualDescendants().OfType<ComboBoxItem>()
            .First(item => item.DataContext is string name && name == "Sunday");
        Click(window, sunday);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Sunday", files.SelectedName);
        Assert.Equal(new[] { "Holy" }, files.Preview.Select(row => row.Title).ToArray());
        Assert.False(combo.IsDropDownOpen);
        window.Close();
    }

    /// <summary>
    /// The corner button, Cancel, and Escape dismiss the dialog and leave the store unchanged.
    /// </summary>
    [AvaloniaFact]
    public void Close_cancel_and_escape_dismiss_without_saving()
    {
        var store = new MemoryPlaylists();
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        files.Name = "Evening";
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        Click(window, Find<Button>(window, "PART_Close"));
        Assert.False(window.IsVisible);
        Assert.False(store.Exists("Evening"));

        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        files.Name = "Evening";
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        Click(window, Find<Button>(window, "PART_Cancel"));
        Assert.False(window.IsVisible);
        Assert.False(store.Exists("Evening"));

        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        files.Name = "Evening";
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        window.KeyPress(Key.Escape, RawInputModifiers.None, default, "");
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
        Assert.False(store.Exists("Evening"));
    }

    /// <summary>
    /// Save writes the preview under the typed name and closes. Open accepts the selected playlist.
    /// </summary>
    [AvaloniaFact]
    public void Save_and_open_buttons_accept_and_close()
    {
        var store = new MemoryPlaylists();
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginSave(new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        var name = Find<TextBox>(window, "PART_Name");
        name.Focus();
        foreach (var letter in "Evening")
            window.KeyTextInput(letter.ToString());
        Dispatcher.UIThread.RunJobs();

        var accept = Find<Button>(window, "PART_Accept");
        Assert.NotNull(accept.Command);
        Assert.True(accept.IsEnabled);
        Click(window, accept);

        Assert.False(window.IsVisible);
        Assert.Equal(new[] { "Holy" }, store.Load("Evening").Select(item => item.Name).ToArray());

        files.BeginOpen();
        window = new PlaylistFileWindow { DataContext = files };
        window.Show();
        files.SelectedName = "Evening";
        Dispatcher.UIThread.RunJobs();
        accept = Find<Button>(window, "PART_Accept");
        Click(window, accept);
        Assert.False(window.IsVisible);
        Assert.Equal(new[] { "Holy" }, files.AcceptedItems?.Select(item => item.Name).ToArray());
    }

    /// <summary>
    /// Keyboard focus still opens the saved-name list.
    /// </summary>
    [AvaloniaFact]
    public void Focusing_the_playlist_selector_opens_the_list()
    {
        var store = new MemoryPlaylists();
        store.Save("Sunday", new[] { new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio } });
        var files = new PlaylistFileViewModel(store, new IdleDialog());
        files.BeginOpen();
        var window = new PlaylistFileWindow { DataContext = files };
        window.Show();

        var combo = Find<ComboBox>(window, "PART_Selector");
        combo.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.True(combo.IsDropDownOpen);
        window.Close();
    }

    private static void Click(Window window, Control target)
    {
        window.UpdateLayout();
        var at = target.TranslatePoint(new Point(8, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static T Find<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static HashSet<string?> Names(Control root) =>
        root.GetVisualDescendants().OfType<Control>().Select(control => control.Name).ToHashSet();

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }

    private sealed class MemoryPlaylists : IPlaylistStore
    {
        private readonly Dictionary<string, List<MediaFile>> _playlists = new(StringComparer.Ordinal);

        public void Save(string name, IReadOnlyList<MediaFile> items) =>
            _playlists[name] = items.ToList();

        public IReadOnlyList<string> ListNames() => _playlists.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();

        public IReadOnlyList<MediaFile> Load(string name) =>
            _playlists.TryGetValue(name, out var items) ? items : [];

        public void Delete(string name) => _playlists.Remove(name);

        public bool Exists(string name) => _playlists.ContainsKey(name);
    }
}
