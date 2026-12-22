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
using Avalonia.Input;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Drives;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;

namespace Adoracion.UITests;

/// <summary>
/// The USB tab lists every connected stick when more than one is present. A snapshot stands in for a live device.
/// </summary>
public class UsbDrivePickerTests
{
    /// <summary>
    /// One stick shows the USB tab and does not offer a menu.
    /// </summary>
    [AvaloniaFact]
    public void One_drive_has_no_menu()
    {
        using var session = PickerSession.Open(sticks: 1);

        var usb = Assert.Single(session.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Null(TabContainer(session.Library, usb).ContextMenu);
        Assert.Equal(session.Stick, usb.Folder);
        session.Window.Close();
    }

    /// <summary>
    /// Two sticks are listed by name, the current one is checked, and choosing the other lists that folder.
    /// </summary>
    [AvaloniaFact]
    public void Two_drives_list_both_and_the_selection_switches_the_folder()
    {
        using var session = PickerSession.Open(sticks: 2);
        var usb = Assert.Single(session.ViewModel.Tabs, tab => tab.IsUsb);
        session.ViewModel.SelectedTab = usb;
        LibraryWait.UntilLoaded(session.ViewModel);
        session.Window.UpdateLayout();

        var item = TabContainer(session.Library, usb);
        var entries = MenuEntries(item);
        Assert.Equal(2, entries.Length);
        Assert.Equal("HYMNS", entries[0].Header);
        Assert.Equal("CHOIR", entries[1].Header);
        Assert.Equal(MenuItemToggleType.CheckBox, entries[0].ToggleType);
        Assert.True(entries[0].IsChecked);
        Assert.False(entries[1].IsChecked);
        Assert.Equal("E", entries[0].CommandParameter);
        Assert.Equal("F", entries[1].CommandParameter);

        Press(item, session.Window);
        Assert.True(item.ContextMenu!.IsOpen);
        item.ContextMenu.Close();

        entries[1].Command!.Execute(entries[1].CommandParameter);
        LibraryWait.UntilLoaded(session.ViewModel);
        session.Window.UpdateLayout();

        usb = Assert.Single(session.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(session.Choir, usb.Folder);
        Assert.Equal("F", usb.SelectedDriveId);
        Assert.Contains(session.ViewModel.Visible, row => row.Name == "second.mp3");
        Assert.DoesNotContain(session.ViewModel.Visible, row => row.Name == "first.mp3");
        entries = MenuEntries(TabContainer(session.Library, usb));
        Assert.False(entries[0].IsChecked);
        Assert.True(entries[1].IsChecked);
        session.Window.Close();
    }

    /// <summary>
    /// Removing the selected stick clears its menu and lists a stick that remains. An empty snapshot hides the tab.
    /// </summary>
    [AvaloniaFact]
    public void A_removed_selected_drive_clears_and_an_empty_snapshot_hides_the_tab()
    {
        using var session = PickerSession.Open(sticks: 2);
        session.ViewModel.SelectDriveCommand.Execute("F");
        LibraryWait.UntilLoaded(session.ViewModel);
        session.Window.UpdateLayout();

        session.Drives.Volumes.RemoveAll(volume => volume.Id == "F");
        session.ViewModel.RefreshDrives();
        session.Window.UpdateLayout();

        var usb = Assert.Single(session.ViewModel.Tabs, tab => tab.IsUsb);
        Assert.Equal(session.Stick, usb.Folder);
        Assert.Equal("E", usb.SelectedDriveId);
        Assert.Null(TabContainer(session.Library, usb).ContextMenu);

        session.Drives.Volumes.Clear();
        var thrown = Record.Exception(() => session.ViewModel.RefreshDrives());
        session.Window.UpdateLayout();

        Assert.Null(thrown);
        Assert.DoesNotContain(session.ViewModel.Tabs, tab => tab.IsUsb);
        session.Window.Close();
    }

    private static ListBoxItem TabContainer(LibraryView library, LibraryTab tab)
    {
        var tabs = library.FindControl<ListBox>("FavoritesTab")!;
        var container = tabs.ContainerFromItem(tab) as ListBoxItem;
        Assert.NotNull(container);
        return container;
    }

    private static MenuItem[] MenuEntries(ListBoxItem item)
    {
        var menu = item.ContextMenu;
        Assert.NotNull(menu);
        return menu.Items.OfType<MenuItem>().ToArray();
    }

    private static void Press(Control origin, Window window)
    {
        var point = origin.TranslatePoint(new Point(4, 4), window)!.Value;
        origin.RaiseEvent(new PointerPressedEventArgs(
            origin,
            new Pointer(1, PointerType.Mouse, true),
            window,
            point,
            1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));
    }

    private sealed class PickerSession : IDisposable
    {
        private PickerSession(string root, MainWindow window, LibraryView library, LibraryViewModel viewModel, SnapshotDrives drives, string stick, string choir)
        {
            Root = root;
            Window = window;
            Library = library;
            ViewModel = viewModel;
            Drives = drives;
            Stick = stick;
            Choir = choir;
        }

        public string Root { get; }

        public MainWindow Window { get; }

        public LibraryView Library { get; }

        public LibraryViewModel ViewModel { get; }

        public SnapshotDrives Drives { get; }

        public string Stick { get; }

        public string Choir { get; }

        public static PickerSession Open(int sticks)
        {
            var root = Path.Combine(Path.GetTempPath(), "adoracion-usb-" + Guid.NewGuid().ToString("N"));
            var music = Path.Combine(root, "Music");
            var hymns = Path.Combine(music, HymnLibraryLocation.MusicFolderName);
            var stick = Path.Combine(root, "stick");
            var choir = Path.Combine(root, "choir");
            Directory.CreateDirectory(hymns);
            Directory.CreateDirectory(stick);
            Directory.CreateDirectory(choir);
            File.WriteAllBytes(Path.Combine(stick, "first.mp3"), []);
            File.WriteAllBytes(Path.Combine(choir, "second.mp3"), []);

            var drives = new SnapshotDrives();
            drives.Volumes.Add(new DriveVolume("E", "HYMNS", stick, isSystem: false));
            if (sticks > 1)
                drives.Volumes.Add(new DriveVolume("F", "CHOIR", choir, isSystem: false));

            var viewModel = new LibraryViewModel(
                new IdlePlayback(),
                new MemoryFavorites(),
                new RecordingReveal(),
                new IdleDialog(),
                new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()),
                music,
                legacyFolder: null,
                configuredFolders: Array.Empty<string>(),
                drives: drives,
                scheduler: new AvaloniaUiScheduler());
            LibraryWait.UntilLoaded(viewModel);

            var window = new MainWindow { DataContext = new object(), Width = 1100, Height = 700 };
            var library = window.FindControl<LibraryView>("Library")!;
            library.DataContext = viewModel;
            window.Show();
            window.UpdateLayout();
            return new PickerSession(root, window, library, viewModel, drives, stick, choir);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    private sealed class SnapshotDrives : IDriveSource
    {
        public List<DriveVolume> Volumes { get; } = [];

        public IReadOnlyList<DriveVolume> Snapshot() => Volumes.ToArray();
    }

    private sealed class MemoryFavorites : IFavoriteStore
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

    private sealed class RecordingReveal : IFileReveal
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
