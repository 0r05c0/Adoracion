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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.UITests;

/// <summary>
/// The playlist list shows the bound titles.
/// </summary>
public class PlaylistPanelTests
{
    /// <summary>
    /// The list contains the session titles.
    /// </summary>
    [AvaloniaFact]
    public void List_shows_the_bound_titles()
    {
        var session = new PlaylistSession();
        session.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp3" });
        session.Insert(new MediaFile { Name = "Worthy", FilePath = "worthy.mp3" });
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 320, Height = 240 };
        window.Show();

        var titles = view.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();
        Assert.Contains("Holy", titles);
        Assert.Contains("Worthy", titles);
        window.Close();
    }

    /// <summary>
    /// A shown list keeps one row per file when play and add rebuild it.
    /// </summary>
    [AvaloniaFact]
    public async Task Shown_list_does_not_duplicate_rows_when_play_or_add_rebuilds_it()
    {
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();

        await viewModel.PlayFromLibraryAsync(File("Holy"));
        await viewModel.PlayFromLibraryAsync(File("Worthy"));
        viewModel.Add(File("Amen"));

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        Assert.Equal(3, list.ItemCount);
        Assert.Equal(new[] { "Holy", "Worthy", "Amen" }, Titles(viewModel));
        Assert.Equal(new[] { 1, 2, 3 }, viewModel.Items.Select(item => item.Index).ToArray());
        window.Close();
    }

    private static MediaFile File(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static string[] Titles(PlaylistViewModel viewModel) =>
        viewModel.Items.Select(item => item.Title).ToArray();

    private sealed class IdlePlayback : IPlaybackService
    {
        public bool IsPlaying => false;

        public event EventHandler? PlaybackStateChanged
        {
            add { }
            remove { }
        }

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
        }

        public void Stop()
        {
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => 0;

        public void SetTime(long time)
        {
        }

        public long GetDuration() => 0;

        public void Dispose()
        {
        }
    }

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }
}
