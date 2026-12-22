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
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Avalonia;
using Avalonia.Headless.XUnit;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Drives;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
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
        Assert.NotNull(library.FindControl<Button>("AddLibraryTab"));
        window.Close();
    }

    /// <summary>
    /// The add-tab button opens Settings on the folders page. A window that is already open moves back to that page.
    /// The hymns path is editable, the hymns row has no delete button, and an extra folder card shows the tab folder name.
    /// </summary>
    [AvaloniaFact]
    public async Task Add_tab_button_opens_settings_folder_options()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-add-tab-" + Guid.NewGuid().ToString("N"));
        var music = Path.Combine(root, "Music");
        var hymns = Path.Combine(music, HymnLibraryLocation.MusicFolderName);
        var choir = Path.Combine(root, "Choir");
        Directory.CreateDirectory(hymns);
        Directory.CreateDirectory(choir);
        try
        {
            var store = new MemorySettings();
            var foldersPage = new FoldersSettingsViewModel(store, hymns);
            var window = new MainWindow { Width = 1100, Height = 720 };
            window.UseSettings(() => new SettingsViewModel(folders: foldersPage));
            var viewModel = new LibraryViewModel(
                new IdlePlayback(),
                new EmptyFavorites(),
                new IdleReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                music,
                Path.Combine(root, "Hymns"),
                Array.Empty<string>());
            viewModel.OpenFolderSettings = window.OpenFolderSettings;
            window.Show();
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = viewModel;
            window.UpdateLayout();

            var add = library.FindControl<Button>("AddLibraryTab")!;
            add.Command!.Execute(null);
            var opened = Assert.Single(window.OwnedWindows.OfType<SettingsWindow>());
            var settings = Assert.IsType<SettingsViewModel>(opened.DataContext);
            Assert.Equal("folders", settings.SelectedPage!.Id);

            settings.ShowPage("language");
            add.Command.Execute(null);
            Assert.Same(opened, Assert.Single(window.OwnedWindows.OfType<SettingsWindow>()));
            Assert.Equal("folders", settings.SelectedPage!.Id);
            opened.UpdateLayout();

            var folders = opened.GetVisualDescendants().OfType<FoldersSettingsView>().Single();
            Assert.Contains(
                folders.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && block.Text == "Hymns");
            var pathBox = folders.GetVisualDescendants().OfType<TextBox>().First(box => box.IsVisible && box.Text == hymns);
            Assert.Equal(hymns, pathBox.Text);
            Assert.DoesNotContain(
                folders.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("row-remove") && button.IsVisible);

            await foldersPage.AddCommand.ExecuteAsync(choir);
            opened.UpdateLayout();
            Assert.Contains(
                folders.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && block.Text == "Choir");
            Assert.Contains(
                folders.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("row-remove") && button.IsVisible);

            opened.Close();
            window.Close();
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// At three extra folders the add box is hidden, the add button is disabled, and its tooltip is the cap notice.
    /// Removing a folder shows the add box again. No dialog is opened.
    /// </summary>
    [AvaloniaFact]
    public async Task Folder_cap_hides_the_add_box_and_disables_the_add_button()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-folder-cap-" + Guid.NewGuid().ToString("N"));
        var hymns = Path.Combine(root, "Adoracion");
        var extras = new[]
        {
            Path.Combine(root, "One"),
            Path.Combine(root, "Two"),
            Path.Combine(root, "Three")
        };
        Directory.CreateDirectory(hymns);
        foreach (var folder in extras)
            Directory.CreateDirectory(folder);
        try
        {
            var store = new MemorySettings();
            var foldersPage = new FoldersSettingsViewModel(store, hymns);
            var window = new MainWindow { Width = 1100, Height = 720 };
            window.UseSettings(() => new SettingsViewModel(folders: foldersPage));
            var viewModel = new LibraryViewModel(
                new IdlePlayback(),
                new EmptyFavorites(),
                new IdleReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                hymns,
                Path.Combine(root, "Hymns"),
                Array.Empty<string>());
            viewModel.OpenFolderSettings = window.OpenFolderSettings;
            window.Show();
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = viewModel;
            window.UpdateLayout();

            library.FindControl<Button>("AddLibraryTab")!.Command!.Execute(null);
            var opened = Assert.Single(window.OwnedWindows.OfType<SettingsWindow>());
            opened.UpdateLayout();
            var folders = opened.GetVisualDescendants().OfType<FoldersSettingsView>().Single();
            var addBox = folders.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.PlaceholderText == foldersPage.AddText);
            var addButton = folders.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("primary"));

            Assert.True(addBox.IsVisible);
            Assert.True(addButton.IsEnabled);

            foreach (var folder in extras)
                await foldersPage.AddCommand.ExecuteAsync(folder);
            opened.UpdateLayout();

            Assert.False(addBox.IsVisible);
            Assert.False(addButton.IsEnabled);
            Assert.Equal(FoldersSettingsViewModel.MaxFoldersMessage, ToolTip.GetTip(addButton));
            Assert.True(ToolTip.GetShowOnDisabled(addButton));
            Assert.Empty(opened.OwnedWindows);

            foldersPage.RemoveCommand.Execute(foldersPage.Folders.Single(row => row.Path == extras[2]));
            opened.UpdateLayout();

            Assert.True(addBox.IsVisible);
            Assert.True(addButton.IsEnabled);
            Assert.Equal(string.Empty, ToolTip.GetTip(addButton));

            opened.Close();
            window.Close();
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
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
                Array.Empty<string>(),
                scheduler: new AvaloniaUiScheduler());
            LibraryWait.UntilLoaded(viewModel);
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

    /// <summary>
    /// The tab row sits above the search box, and the search box holds its own icon and clear button.
    /// </summary>
    [AvaloniaFact]
    public void Tabs_sit_above_a_search_box_with_icon_and_clear_button()
    {
        using var empty = new EmptyLibrary();
        var (window, library) = empty.Show();

        var tabs = library.FindControl<ListBox>("FavoritesTab")!;
        var search = library.FindControl<TextBox>("LibrarySearch")!;
        var clear = library.FindControl<Button>("LibrarySearchClear")!;
        Assert.True(tabs.TranslatePoint(new Point(), window)!.Value.Y < search.TranslatePoint(new Point(), window)!.Value.Y);
        Assert.IsType<Avalonia.Controls.PathIcon>(search.InnerLeftContent);
        Assert.Same(search, clear.FindAncestorOfType<TextBox>());
        Assert.False(clear.IsVisible);

        empty.ViewModel.Search = "abc";
        Assert.True(clear.IsVisible);
        clear.Command!.Execute(null);
        Assert.Equal(string.Empty, empty.ViewModel.Search);
        window.Close();
    }

    /// <summary>
    /// An empty folder tab shows a folder icon, and the empty favorites tab shows a star.
    /// </summary>
    [AvaloniaFact]
    public void Empty_tabs_show_a_folder_or_a_star()
    {
        using var empty = new EmptyLibrary();
        var (window, library) = empty.Show();

        var folder = library.FindControl<Control>("LibraryEmptyFolder")!;
        var star = library.FindControl<Control>("LibraryEmptyStar")!;
        Assert.True(library.FindControl<Control>("LibraryEmpty")!.IsVisible);
        Assert.True(folder.IsVisible);
        Assert.False(star.IsVisible);

        empty.ViewModel.SelectedTab = empty.ViewModel.Tabs[1];
        LibraryWait.UntilLoaded(empty.ViewModel);
        Assert.False(folder.IsVisible);
        Assert.True(star.IsVisible);
        window.Close();
    }

    /// <summary>
    /// The window and the list share the surface color, and the selected tab is underlined in the main blue.
    /// </summary>
    [AvaloniaFact]
    public void Window_list_and_selected_tab_use_the_theme_colors()
    {
        using var empty = new EmptyLibrary();
        var (window, library) = empty.Show();

        Assert.Equal(Avalonia.Media.Color.Parse("#1a1f2e"), ((Avalonia.Media.ISolidColorBrush)window.FindControl<Border>("WindowFrame")!.Background!).Color);
        var rows = library.FindControl<ListBox>("LibraryRows")!;
        Assert.Equal(Avalonia.Media.Colors.Transparent, ((Avalonia.Media.ISolidColorBrush)rows.Background!).Color);

        var tabs = library.FindControl<ListBox>("FavoritesTab")!;
        var underlines = tabs.GetVisualDescendants().OfType<Border>().Where(border => border.Name == "TabUnderline").ToList();
        Assert.Equal(2, underlines.Count);
        Assert.Equal(Avalonia.Media.Color.Parse("#1e4ddc"), ((Avalonia.Media.ISolidColorBrush)underlines[0].Background!).Color);
        Assert.Equal(Avalonia.Media.Colors.Transparent, ((Avalonia.Media.ISolidColorBrush)underlines[1].Background!).Color);
        window.Close();
    }

    /// <summary>
    /// The USB icon is in the tab strip only while a flash drive is connected.
    /// </summary>
    [AvaloniaFact]
    public void Usb_icon_is_shown_only_while_a_drive_is_connected()
    {
        using var hidden = new EmptyLibrary();
        var (hiddenWindow, hiddenLibrary) = hidden.Show();
        var hiddenTabs = hiddenLibrary.FindControl<ListBox>("FavoritesTab")!;
        Assert.Equal(2, hiddenTabs.ItemCount);
        Assert.DoesNotContain(hiddenTabs.GetVisualDescendants().OfType<PathIcon>(), icon => icon.IsVisible);
        hiddenWindow.Close();

        using var shown = new EmptyLibrary(withDrive: true);
        var (window, library) = shown.Show();
        var tabs = library.FindControl<ListBox>("FavoritesTab")!;
        Assert.Equal(3, tabs.ItemCount);
        Assert.Single(tabs.GetVisualDescendants().OfType<PathIcon>(), icon => icon.IsVisible);

        shown.ViewModel.SelectedTab = shown.ViewModel.Tabs.Single(tab => tab.IsUsb);
        LibraryWait.UntilLoaded(shown.ViewModel);
        window.UpdateLayout();
        var rows = library.FindControl<ListBox>("LibraryRows")!;
        Assert.True(rows.IsVisible);
        Assert.Equal(1, rows.ItemCount);
        window.Close();
    }

    private sealed class EmptyLibrary : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "adoracion-empty-" + Guid.NewGuid().ToString("N"));

        public EmptyLibrary(bool withDrive = false)
        {
            var music = Path.Combine(_root, "Music");
            Directory.CreateDirectory(Path.Combine(music, HymnLibraryLocation.MusicFolderName));
            IDriveSource? drives = null;
            if (withDrive)
            {
                var stick = Path.Combine(_root, "stick");
                Directory.CreateDirectory(stick);
                File.WriteAllBytes(Path.Combine(stick, "live.mp3"), Array.Empty<byte>());
                drives = new SnapshotDrives(new DriveVolume("E", "HYMNS", stick, isSystem: false));
            }

            ViewModel = new LibraryViewModel(
                new IdlePlayback(),
                new EmptyFavorites(),
                new IdleReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                music,
                Path.Combine(_root, "Hymns"),
                Array.Empty<string>(),
                drives: drives,
                scheduler: new AvaloniaUiScheduler());
            LibraryWait.UntilLoaded(ViewModel);
        }

        public LibraryViewModel ViewModel { get; }

        public (MainWindow Window, LibraryView Library) Show()
        {
            var window = new MainWindow { DataContext = new object(), Width = 900, Height = 600 };
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = ViewModel;
            window.Show();
            return (window, library);
        }

        public void Dispose() => Directory.Delete(_root, recursive: true);
    }

    private sealed class SnapshotDrives : IDriveSource
    {
        private readonly DriveVolume[] _volumes;

        public SnapshotDrives(params DriveVolume[] volumes) => _volumes = volumes;

        public IReadOnlyList<DriveVolume> Snapshot() => _volumes;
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
