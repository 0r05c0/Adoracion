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
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Favorites;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Library row actions wired to the playlist session.
/// </summary>
public class PlaylistLibraryIntegrationTests
{
    /// <summary>
    /// The library plus button appends once. Play uses the playlist interrupt rules.
    /// </summary>
    [Fact]
    public async Task Library_plus_and_play_use_the_session()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, playback, new QuietDialogs());
        using var library = TempLibrary.Create(playback);
        library.ViewModel.Enqueue = playlist.Add;
        library.ViewModel.PlayInPlaylist = playlist.PlayFromLibraryAsync;

        var file = library.ViewModel.Visible[0];
        library.ViewModel.AddToPlaylistCommand.Execute(file);
        library.ViewModel.AddToPlaylistCommand.Execute(file);
        Assert.Single(session.Items);

        await library.ViewModel.PlayCommand.ExecuteAsync(library.ViewModel.Visible[1]);
        Assert.Equal(2, session.Items.Count);
        Assert.Contains("play:", playback.Calls[^1]);
    }

    private sealed class QuietDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);
    }

    private sealed class TempLibrary : IDisposable
    {
        private TempLibrary(string root, LibraryViewModel viewModel)
        {
            Root = root;
            ViewModel = viewModel;
        }

        public string Root { get; }

        public LibraryViewModel ViewModel { get; }

        public static TempLibrary Create(FakePlaybackService playback)
        {
            var root = Path.Combine(Path.GetTempPath(), "adoracion-playlist-" + Guid.NewGuid().ToString("N"));
            var hymns = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
            Directory.CreateDirectory(hymns);
            File.WriteAllBytes(Path.Combine(hymns, "hymn-a.mp3"), Array.Empty<byte>());
            File.WriteAllBytes(Path.Combine(hymns, "hymn-b.mp3"), Array.Empty<byte>());

            var viewModel = new LibraryViewModel(
                playback,
                new FakeFavoriteStore(new MediaPathComparer(ignoreCase: true)),
                new RecordingReveal(),
                new QuietDialogs(),
                new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true)),
                root,
                legacyFolder: null,
                configuredFolders: Array.Empty<string>());
            viewModel.WaitForSelectedTab();

            return new TempLibrary(root, viewModel);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    private sealed class RecordingReveal : IFileReveal
    {
        public void Reveal(string path)
        {
        }
    }
}
