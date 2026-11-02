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

using System.IO;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// The library region exposes search, favorites, and the hymns folder button.
/// </summary>
public class LibraryBrowserTests
{
    /// <summary>
    /// The search box, the favorites tab, and the open-folder button are in the shell.
    /// </summary>
    [AvaloniaFact]
    public void Search_favorites_and_open_folder_exist()
    {
        var window = new MainWindow();
        window.Show();

        var library = window.FindControl<LibraryView>("Library");
        Assert.NotNull(library);
        Assert.NotNull(library.FindControl<TextBox>("LibrarySearch"));
        Assert.NotNull(library.FindControl<Control>("FavoritesTab"));
        Assert.NotNull(library.FindControl<Button>("OpenHymnsFolderButton"));
        window.Close();
    }

    /// <summary>
    /// Files in Music/Adoracion stay listed after the library view is shown.
    /// </summary>
    [AvaloniaFact]
    public void Music_folder_files_stay_listed()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-library-" + Guid.NewGuid().ToString("N"));
        var music = Path.Combine(root, "Music");
        var hymns = Path.Combine(music, HymnLibraryLocation.MusicFolderName);
        Directory.CreateDirectory(hymns);
        File.WriteAllText(Path.Combine(hymns, "sunday.mp3"), "a");
        try
        {
            var viewModel = new LibraryViewModel(
                new IdlePlayback(),
                new EmptyFavorites(),
                new IdleReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                music,
                Path.Combine(root, "Hymns"),
                Array.Empty<string>());
            Assert.Contains(viewModel.Visible, row => row.Name == "sunday.mp3");

            var window = new MainWindow { DataContext = new object(), Width = 900, Height = 600 };
            var library = Assert.IsType<LibraryView>(typeof(MainWindow)
                .GetField("Library", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(window));
            Assert.Same(library, window.FindControl<LibraryView>("Library"));
            library.DataContext = viewModel;
            window.Show();

            var rows = library.FindControl<ListBox>("LibraryRows");
            Assert.NotNull(rows);
            Assert.True(rows.IsVisible);
            Assert.Equal(1, rows.ItemCount);
            Assert.Same(viewModel.Tabs[0], viewModel.SelectedTab);
            window.Close();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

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

    private sealed class EmptyFavorites : IFavoriteStore
    {
        public void Add(string path)
        {
        }

        public void Remove(string path)
        {
        }

        public bool Contains(string path) => false;

        public IReadOnlyList<string> GetAll() => [];
    }

    private sealed class IdleReveal : IFileReveal
    {
        public void Reveal(string path)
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
