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

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The folders page keeps the hymns row and caps extra folders at three.
/// </summary>
public class FoldersSettingsViewModelTests
{
    /// <summary>
    /// Removing the hymns row leaves it in place and writes nothing.
    /// </summary>
    [Fact]
    public void Delete_of_the_default_row_does_nothing()
    {
        using var library = TempFolders.Create();
        var page = library.Page;

        page.RemoveCommand.Execute(page.Folders[0]);

        Assert.Single(page.Folders);
        Assert.False(page.Folders[0].CanDelete);
        Assert.True(page.Folders[0].CanEdit);
        Assert.Equal(library.Hymns, page.Folders[0].Path);
        Assert.Equal("Hymns", page.HymnsLabel);
        Assert.Equal("Tracked folder - 1 files", page.Folders[0].Detail);
        Assert.Empty(MediaFolderList.Read(library.Store));
        Assert.Empty(library.Dialogs.Alerts);
    }

    /// <summary>
    /// A removed extra folder leaves the store and the next scan.
    /// </summary>
    [Fact]
    public async Task Delete_of_a_user_folder_removes_it_from_the_next_scan()
    {
        using var library = TempFolders.Create();
        var page = library.Page;
        await page.AddCommand.ExecuteAsync(library.Extra);

        Assert.Equal("Choir", page.Folders.Single(row => row.CanDelete).Name);
        var scanner = new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true));
        Assert.Contains(scanner.Scan(page.ScanRoots), file => file.Name == "choir.mp3");

        page.RemoveCommand.Execute(page.Folders.Single(row => row.CanDelete));

        Assert.Single(page.Folders);
        Assert.Empty(MediaFolderList.Read(library.Store));
        var next = scanner.Scan(page.ScanRoots);
        Assert.Contains(next, file => file.Name == "hymn.mp3");
        Assert.DoesNotContain(next, file => file.Name == "choir.mp3");
    }

    /// <summary>
    /// Extra folders are accepted until three exist. The fourth is refused and the add button shows the cap tooltip. The hymns row is not counted.
    /// </summary>
    [Fact]
    public async Task Add_is_accepted_until_three_user_folders_and_then_refused()
    {
        using var library = TempFolders.Create();
        var page = library.Page;
        var folders = new[]
        {
            library.Extra,
            Path.Combine(library.Root, "two"),
            Path.Combine(library.Root, "three"),
            Path.Combine(library.Root, "four")
        };
        foreach (var folder in folders)
            Directory.CreateDirectory(folder);

        await page.AddCommand.ExecuteAsync(folders[0]);
        await page.AddCommand.ExecuteAsync(folders[1]);
        await page.AddCommand.ExecuteAsync(folders[2]);

        Assert.Equal(3, page.Folders.Count(row => row.CanDelete));
        Assert.Equal(4, page.Folders.Count);
        Assert.False(page.CanAdd);
        Assert.False(page.CanSubmitAdd);
        Assert.Equal(FoldersSettingsViewModel.MaxFoldersMessage, page.MaxFoldersTip);
        Assert.Empty(library.Dialogs.Alerts);
        Assert.Equal(folders.Take(3), MediaFolderList.Read(library.Store));

        await page.AddCommand.ExecuteAsync(folders[3]);

        Assert.Equal(3, page.Folders.Count(row => row.CanDelete));
        Assert.Empty(library.Dialogs.Alerts);
        Assert.DoesNotContain(folders[3], MediaFolderList.Read(library.Store));

        page.RemoveCommand.Execute(page.Folders.Single(row => row.Path == folders[2]));
        Assert.True(page.CanAdd);
        Assert.True(page.CanSubmitAdd);
        Assert.Equal(string.Empty, page.MaxFoldersTip);
    }

    /// <summary>
    /// An empty draft opens the folder picker and stores the chosen folder.
    /// </summary>
    [Fact]
    public async Task Add_uses_the_folder_picker_when_the_draft_is_empty()
    {
        using var library = TempFolders.Create();
        var picked = Path.Combine(library.Root, "picked");
        Directory.CreateDirectory(picked);
        var page = new FoldersSettingsViewModel(
            library.Store,
            library.Hymns,
            pickFolder: () => Task.FromResult<string?>(picked));

        await page.AddCommand.ExecuteAsync(null);

        Assert.Contains(picked, MediaFolderList.Read(library.Store));
        Assert.Equal("Tracked folder - 0 files", page.Folders.Single(row => row.CanDelete).Detail);
    }

    /// <summary>
    /// A missing path, a file, and an illegal path stay out of the store and mark the text box. A real folder clears the mark and is reported.
    /// </summary>
    [Fact]
    public async Task The_add_box_rejects_a_path_that_is_not_a_folder()
    {
        using var library = TempFolders.Create();
        var added = new List<string>();
        var page = new FoldersSettingsViewModel(
            library.Store,
            library.Hymns,
            folderAdded: added.Add);

        page.DraftPath = Path.Combine(library.Root, "missing");
        Assert.True(page.HasPathError);
        Assert.Equal(FoldersSettingsViewModel.InvalidFolderMessage, page.PathError);

        await page.AddCommand.ExecuteAsync(null);

        Assert.Empty(MediaFolderList.Read(library.Store));
        Assert.Empty(added);
        Assert.True(page.HasPathError);

        var file = Path.Combine(library.Root, "notes.txt");
        File.WriteAllBytes(file, []);
        await page.AddCommand.ExecuteAsync(file);

        Assert.Equal(FoldersSettingsViewModel.InvalidFolderMessage, page.PathError);
        Assert.Empty(added);

        await page.AddCommand.ExecuteAsync(library.Root + "\0bad");
        Assert.Empty(added);

        page.DraftPath = library.Extra;
        Assert.False(page.HasPathError);
        Assert.Equal(string.Empty, page.PathError);

        await page.AddCommand.ExecuteAsync(null);

        Assert.Equal(library.Extra, Assert.Single(added));
        Assert.Equal(string.Empty, page.DraftPath);
        Assert.False(page.HasPathError);
        Assert.Contains(library.Extra, MediaFolderList.Read(library.Store));
    }

    /// <summary>
    /// Removing an extra folder reports that path so the library can close its tab.
    /// </summary>
    [Fact]
    public async Task Removing_a_folder_reports_its_path()
    {
        using var library = TempFolders.Create();
        string? removed = null;
        var page = new FoldersSettingsViewModel(
            library.Store,
            library.Hymns,
            folderRemoved: path => removed = path);
        await page.AddCommand.ExecuteAsync(library.Extra);

        var stored = page.Folders.Single(row => row.CanDelete).Path;
        page.RemoveCommand.Execute(page.Folders.Single(row => row.CanDelete));

        Assert.Equal(stored, removed);
        Assert.Empty(MediaFolderList.Read(library.Store));
    }

    /// <summary>
    /// The hymns path can be changed. A path that is not a folder is refused and the saved path stays. The row still cannot be removed.
    /// </summary>
    [Fact]
    public void Hymns_path_can_be_edited_and_an_invalid_path_is_refused()
    {
        using var library = TempFolders.Create();
        string? changed = null;
        var page = new FoldersSettingsViewModel(
            library.Store,
            library.Hymns,
            hymnsChanged: path => changed = path);
        var moved = Path.Combine(library.Root, "Moved");
        Directory.CreateDirectory(moved);
        File.WriteAllBytes(Path.Combine(moved, "moved.mp3"), []);

        page.Folders[0].Path = Path.Combine(library.Root, "missing");
        page.ApplyHymnsCommand.Execute(null);
        Assert.True(page.Folders[0].HasPathError);
        Assert.Equal(FoldersSettingsViewModel.InvalidFolderMessage, page.Folders[0].PathError);
        Assert.Equal(string.Empty, library.Store.GetSetting(SettingKeys.HymnsFolder));
        Assert.Null(changed);
        Assert.False(page.Folders[0].CanDelete);

        page.Folders[0].Path = moved;
        page.ApplyHymnsCommand.Execute(null);

        Assert.False(page.Folders[0].HasPathError);
        Assert.Equal(moved, page.Folders[0].Path);
        Assert.Equal("Tracked folder - 1 files", page.Folders[0].Detail);
        Assert.Equal(moved, library.Store.GetSetting(SettingKeys.HymnsFolder));
        Assert.Equal(moved, changed);
        Assert.False(page.Folders[0].CanDelete);

        var again = new FoldersSettingsViewModel(library.Store, library.Hymns);
        Assert.Equal(moved, again.Folders[0].Path);
        Assert.False(again.Folders[0].CanDelete);
    }

    /// <summary>
    /// Typing a parent folder does not save it. The path is stored only when the edit is applied.
    /// </summary>
    [Fact]
    public void Hymns_path_is_not_saved_until_the_edit_is_applied()
    {
        using var library = TempFolders.Create();
        var page = library.Page;
        var parent = library.Root;

        page.Folders[0].Path = parent;

        Assert.Equal(string.Empty, library.Store.GetSetting(SettingKeys.HymnsFolder));

        page.ApplyHymnsCommand.Execute(null);

        Assert.Equal(parent, library.Store.GetSetting(SettingKeys.HymnsFolder));
        Assert.Equal(parent, page.Folders[0].Path);
    }

    /// <summary>
    /// Browsing stores the chosen hymns folder. Choosing the same folder as an extra row drops that extra row.
    /// </summary>
    [Fact]
    public async Task Browse_changes_the_hymns_folder_and_drops_a_matching_extra_row()
    {
        using var library = TempFolders.Create();
        var page = new FoldersSettingsViewModel(
            library.Store,
            library.Hymns,
            pickFolder: () => Task.FromResult<string?>(library.Extra));
        await page.AddCommand.ExecuteAsync(library.Extra);
        Assert.Single(page.Folders, row => row.CanDelete);

        await page.BrowseHymnsCommand.ExecuteAsync(null);

        Assert.Equal(library.Extra, page.Folders[0].Path);
        Assert.False(page.Folders[0].CanDelete);
        Assert.DoesNotContain(page.Folders, row => row.CanDelete);
        Assert.Equal(library.Extra, library.Store.GetSetting(SettingKeys.HymnsFolder));
        Assert.Empty(MediaFolderList.Read(library.Store));
    }

    /// <summary>
    /// A legacy hymns folder that wins story 7 is the row the operator sees, and it still cannot be removed.
    /// </summary>
    [Fact]
    public void Legacy_hymns_folder_is_the_fixed_row()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-legacy-" + Guid.NewGuid().ToString("N"));
        var music = Path.Combine(root, "Music");
        var legacy = Path.Combine(root, "Hymns");
        Directory.CreateDirectory(legacy);
        File.WriteAllBytes(Path.Combine(legacy, "old.mp3"), []);
        try
        {
            var resolved = new HymnLibraryLocation().Resolve(music, legacy, _ => true);
            var page = new FoldersSettingsViewModel(new FakeSettingsStore(), resolved);

            Assert.Equal(legacy, page.Folders[0].Path);
            Assert.False(page.Folders[0].CanDelete);
            Assert.True(page.Folders[0].CanEdit);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private sealed class TempFolders : IDisposable
    {
        private TempFolders(string root, string hymns, string extra, FakeSettingsStore store, RecordingDialogs dialogs)
        {
            Root = root;
            Hymns = hymns;
            Extra = extra;
            Store = store;
            Dialogs = dialogs;
            Page = new FoldersSettingsViewModel(store, hymns);
        }

        public string Root { get; }

        public string Hymns { get; }

        public string Extra { get; }

        public FakeSettingsStore Store { get; }

        public RecordingDialogs Dialogs { get; }

        public FoldersSettingsViewModel Page { get; }

        public static TempFolders Create()
        {
            var root = Path.Combine(Path.GetTempPath(), "adoracion-folders-" + Guid.NewGuid().ToString("N"));
            var hymns = Path.Combine(root, "Adoracion");
            var extra = Path.Combine(root, "Choir");
            Directory.CreateDirectory(hymns);
            Directory.CreateDirectory(extra);
            File.WriteAllBytes(Path.Combine(hymns, "hymn.mp3"), []);
            File.WriteAllBytes(Path.Combine(extra, "choir.mp3"), []);
            return new TempFolders(root, hymns, extra, new FakeSettingsStore(), new RecordingDialogs());
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    private sealed class RecordingDialogs : IDialogService
    {
        public List<string> Alerts { get; } = [];

        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title)
        {
            Alerts.Add(message);
            return Task.FromResult(DialogOutcome.Accept);
        }

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);
    }
}
