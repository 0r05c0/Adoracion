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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.UITests;

/// <summary>
/// The playlist star and the Favoritos remove button.
/// </summary>
public class FavoriteMarksTests
{
    /// <summary>
    /// A playlist row shows the outline and filled stars, then an X, and no trash icon.
    /// </summary>
    [AvaloniaFact]
    public void Playlist_row_shows_a_star_then_a_close_icon()
    {
        var session = new PlaylistSession();
        session.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp3", Type = MediaType.Audio });
        var store = new MemoryFavorites();
        store.Add("holy.mp3");
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog(), favorites: store);
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 640, Height = 320 };
        window.Show();
        window.UpdateLayout();

        var row = view.FindControl<ListBox>("PlaylistItems")!.ContainerFromIndex(0)!;
        var buttons = row.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(viewModel.ToggleFavoriteCommand, buttons[0].Command);
        Assert.Equal(viewModel.RemoveRowCommand, buttons[1].Command);
        Assert.DoesNotContain("danger", buttons[1].Classes);
        Assert.Contains("row-remove", buttons[1].Classes);
        Assert.Equal(Avalonia.Media.Color.Parse("#FFFFFF"), ((ISolidColorBrush)buttons[1].Foreground!).Color);
        var starX = buttons[0].TranslatePoint(default, window)!.Value.X;
        var closeX = buttons[1].TranslatePoint(default, window)!.Value.X;
        Assert.True(starX < closeX);

        var icons = row.GetVisualDescendants().OfType<PathIcon>().ToList();
        var filled = Assert.Single(icons, icon => SameIcon(icon, "StarFilledIcon"));
        var outline = Assert.Single(icons, icon => SameIcon(icon, "StarOutlineIcon"));
        Assert.Contains(icons, icon => SameIcon(icon, "CloseIcon"));
        Assert.DoesNotContain(icons, icon => SameIcon(icon, "DeleteIcon"));
        Assert.True(filled.IsVisible);
        Assert.False(outline.IsVisible);
        Assert.True(filled.Bounds.Width > 0);
        Assert.True(filled.Bounds.Height > 0);
        window.Close();
    }

    /// <summary>
    /// A Favoritos row has a red X bound to remove. A hymns row has no star.
    /// </summary>
    [AvaloniaFact]
    public void Favorites_row_has_a_danger_remove_button()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-fav-" + Guid.NewGuid().ToString("N"));
        var music = Path.Combine(root, "Music");
        var hymns = Path.Combine(music, HymnLibraryLocation.MusicFolderName);
        Directory.CreateDirectory(hymns);
        var path = Path.Combine(hymns, "sunday.mp3");
        File.WriteAllText(path, "a");
        try
        {
            var store = new MemoryFavorites();
            store.Add(path);
            var viewModel = new LibraryViewModel(
                new IdlePlayback(),
                store,
                new IdleReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                music,
                Path.Combine(root, "Hymns"),
                Array.Empty<string>(),
                scheduler: new AvaloniaUiScheduler());
            LibraryWait.UntilLoaded(viewModel);
            var window = new MainWindow { DataContext = new object(), Width = 900, Height = 600 };
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = viewModel;
            window.Show();
            window.UpdateLayout();

            var rows = library.FindControl<ListBox>("LibraryRows")!;
            var hymnIcons = rows.ContainerFromIndex(0)!.GetVisualDescendants().OfType<PathIcon>();
            Assert.DoesNotContain(hymnIcons, icon => SameIcon(icon, "StarFilledIcon") || SameIcon(icon, "StarOutlineIcon"));
            Assert.DoesNotContain(
                rows.ContainerFromIndex(0)!.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("danger") && button.IsVisible);

            viewModel.SelectedTab = viewModel.Tabs[1];
            LibraryWait.UntilLoaded(viewModel);
            window.UpdateLayout();
            var remove = rows.ContainerFromIndex(0)!.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("danger"));
            Assert.True(remove.IsVisible);
            Assert.Equal(viewModel.RemoveFavoriteCommand, remove.Command);
            Assert.True(SameIcon(remove.GetVisualDescendants().OfType<PathIcon>().Single(), "CloseIcon"));
            window.Close();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static bool SameIcon(PathIcon icon, string key)
    {
        var expected = Application.Current!.FindResource(key);
        return ReferenceEquals(icon.Data, expected) || Equals(icon.Data, expected);
    }

    private sealed class MemoryFavorites : IFavoriteStore
    {
        private readonly List<string> _paths = [];

        public void Add(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && !_paths.Contains(path))
                _paths.Add(path);
        }

        public void Remove(string path) => _paths.Remove(path);

        public bool Contains(string path) => _paths.Contains(path);

        public IReadOnlyList<string> GetAll() => _paths.ToArray();
    }

    private sealed class IdleReveal : IFileReveal
    {
        public void Reveal(string path)
        {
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

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }
}
