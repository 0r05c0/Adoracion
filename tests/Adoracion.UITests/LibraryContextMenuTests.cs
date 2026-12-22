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
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Drives;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;

namespace Adoracion.UITests;

/// <summary>
/// The Hymns tab and each library row expose the open menu. The revealer records a path and starts no process.
/// </summary>
public class LibraryContextMenuTests
{
    /// <summary>
    /// The Hymns tab opens its folder. A row on every tab reveals that file. Other tabs have no tab menu.
    /// </summary>
    [AvaloniaFact]
    public void Hymns_tab_and_library_rows_expose_the_open_menu()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-menu-" + Guid.NewGuid().ToString("N"));
        var music = Path.Combine(root, "Music");
        var hymns = Path.Combine(music, HymnLibraryLocation.MusicFolderName);
        var choir = Path.Combine(root, "Choir");
        var stick = Path.Combine(root, "stick");
        var legacy = Path.Combine(root, "Hymns");
        Directory.CreateDirectory(hymns);
        Directory.CreateDirectory(choir);
        Directory.CreateDirectory(stick);
        var hymnFile = Path.Combine(hymns, "sunday.mp3");
        var choirFile = Path.Combine(choir, "choir.mp3");
        var usbFile = Path.Combine(stick, "live.mp3");
        File.WriteAllBytes(hymnFile, []);
        File.WriteAllBytes(choirFile, []);
        File.WriteAllBytes(usbFile, []);

        var settings = new MemorySettings();
        settings.SetSetting(SettingKeys.Language, "es");
        var translations = new Translations(settings, new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string> { ["Menu_OpenInExplorer"] = "Abrir en Explorador" }
        });
        var favorites = new MemoryFavorites();
        favorites.Add(hymnFile);
        var reveal = new RecordingReveal();
        var viewModel = new LibraryViewModel(
            new IdlePlayback(),
            favorites,
            reveal,
            new IdleDialog(),
            new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
            music,
            legacy,
            new[] { choir },
            translations,
            drives: new SnapshotDrives(new DriveVolume("E", "HYMNS", stick, isSystem: false)),
            scheduler: new AvaloniaUiScheduler());
        LibraryWait.UntilLoaded(viewModel);

        try
        {
            var window = new MainWindow { DataContext = new object(), Width = 1100, Height = 700 };
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = viewModel;
            window.Show();
            window.UpdateLayout();

            Assert.NotNull(library.FindControl<Button>("OpenHymnsFolderButton"));
            Assert.Equal("Abrir en Explorador", viewModel.OpenInExplorerLabel);

            var tabs = library.FindControl<ListBox>("FavoritesTab")!;
            viewModel.ShowMediaFolder(choir);
            LibraryWait.UntilLoaded(viewModel);
            window.UpdateLayout();

            var hymnsTab = TabContainer(tabs, viewModel.Tabs.Single(tab => tab.IsHymns));
            var hymnsEntry = MenuEntry(hymnsTab);
            Assert.Equal(viewModel.OpenInExplorerLabel, hymnsEntry.Header);
            Assert.Same(viewModel.OpenHymnsFolderCommand, hymnsEntry.Command);
            Assert.True(SameIcon(hymnsEntry.Icon as PathIcon, "FolderOpenIcon"));
            var menu = hymnsTab.ContextMenu!;
            menu.Open(hymnsTab);
            Assert.Equal(Color.Parse("#1a1f2e"), ((ISolidColorBrush)menu.Background!).Color);
            Assert.Equal(new CornerRadius(12), menu.CornerRadius);
            menu.Close();

            hymnsEntry.Command!.Execute(hymnsEntry.CommandParameter);
            Assert.Equal(new HymnLibraryLocation().Resolve(music, legacy, _ => true), reveal.Last);

            foreach (var tab in viewModel.Tabs.Where(tab => !tab.IsHymns))
                Assert.Null(TabContainer(tabs, tab).ContextMenu);

            AssertRow(window, library, viewModel, reveal, viewModel.Tabs.Single(tab => tab.IsHymns), hymnFile);
            AssertRow(window, library, viewModel, reveal, viewModel.Tabs.Single(tab => tab.Title == LibraryViewModel.FavoritesTitle), hymnFile);
            AssertRow(window, library, viewModel, reveal, viewModel.Tabs.Single(tab => tab.IsUsb), usbFile);
            AssertRow(window, library, viewModel, reveal, viewModel.Tabs.Single(tab => tab.CanClose), choirFile);
            window.Close();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void AssertRow(Window window, LibraryView library, LibraryViewModel viewModel, RecordingReveal reveal, LibraryTab tab, string path)
    {
        viewModel.SelectedTab = tab;
        LibraryWait.UntilLoaded(viewModel);
        window.UpdateLayout();
        var row = library.FindControl<ListBox>("LibraryRows")!.ContainerFromIndex(0) as ListBoxItem;
        Assert.NotNull(row);
        var entry = MenuEntry(row);
        Assert.Equal(viewModel.OpenInExplorerLabel, entry.Header);
        Assert.Same(viewModel.RevealItemCommand, entry.Command);
        Assert.Equal(path, entry.CommandParameter);
        Assert.True(SameIcon(entry.Icon as PathIcon, "FolderOpenIcon"));
        entry.Command!.Execute(entry.CommandParameter);
        Assert.Equal(path, reveal.Last);
    }

    private static ListBoxItem TabContainer(ListBox tabs, LibraryTab tab)
    {
        var container = tabs.ContainerFromItem(tab) as ListBoxItem;
        Assert.NotNull(container);
        return container;
    }

    private static MenuItem MenuEntry(ListBoxItem item)
    {
        var menu = item.ContextMenu;
        Assert.NotNull(menu);
        return Assert.Single(menu.Items.OfType<MenuItem>());
    }

    private static bool SameIcon(PathIcon? icon, string key)
    {
        var expected = Application.Current!.FindResource(key);
        return icon?.Data is not null && (ReferenceEquals(icon.Data, expected) || Equals(icon.Data, expected));
    }

    private sealed class SnapshotDrives : IDriveSource
    {
        private readonly DriveVolume[] _volumes;

        public SnapshotDrives(params DriveVolume[] volumes) => _volumes = volumes;

        public IReadOnlyList<DriveVolume> Snapshot() => _volumes;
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

    private sealed class MemorySettings : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public event EventHandler<SettingChangedEventArgs>? SettingChanged;

        public string GetSetting(string key, string defaultValue = "") =>
            _values.TryGetValue(key, out var value) ? value : defaultValue;

        public void SetSetting(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            _values[key] = value;
            SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
        }
    }

    private sealed class RecordingReveal : IFileReveal
    {
        public string? Last { get; private set; }

        public void Reveal(string path) => Last = path;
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
