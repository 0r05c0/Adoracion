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
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Shell;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Infrastructure.Localization;

namespace Adoracion.Core.Tests;

/// <summary>
/// Thumbnail buttons follow the transport. Tests use a fake port and do not open a window or call the shell.
/// </summary>
public class ThumbnailToolbarTests
{
    /// <summary>
    /// Queuing buttons before the window is bound does not call the shell.
    /// </summary>
    [Fact]
    public void Set_and_clear_before_bind_do_not_call_the_shell()
    {
        var service = new WindowsThumbnailToolbarService();
        service.SetButtons(new[]
        {
            new ThumbnailButton(ThumbnailButtonId.Previous, "Previous", ThumbnailIconKind.Previous, false),
            new ThumbnailButton(ThumbnailButtonId.PlayPause, "Play", ThumbnailIconKind.Play, false),
            new ThumbnailButton(ThumbnailButtonId.Stop, "Stop", ThumbnailIconKind.Stop, false),
            new ThumbnailButton(ThumbnailButtonId.Next, "Next", ThumbnailIconKind.Next, false)
        });
        service.ClearButtons();
    }

    /// <summary>
    /// The null service accepts updates and never reports a click.
    /// </summary>
    [Fact]
    public void Null_service_ignores_set_and_clear()
    {
        var service = new NullThumbnailToolbarService();
        var raised = 0;
        service.ButtonClicked += (_, _) => raised++;

        service.SetButtons(new[]
        {
            new ThumbnailButton(ThumbnailButtonId.PlayPause, "Play", ThumbnailIconKind.Play, true)
        });
        service.ClearButtons();

        Assert.Equal(0, raised);
    }

    /// <summary>
    /// An empty playlist disables all four buttons and shows Play.
    /// </summary>
    [Fact]
    public void Empty_playlist_disables_all_four_buttons()
    {
        var recorded = new RecordingToolbar();
        using var pair = Pair();
        var toolbar = new MediaThumbnailToolbar(pair.Player, pair.Playlist, recorded);

        var buttons = recorded.Updates[^1];

        Assert.Equal(
            new[] { ThumbnailButtonId.Previous, ThumbnailButtonId.PlayPause, ThumbnailButtonId.Stop, ThumbnailButtonId.Next },
            buttons.Select(button => button.Id).ToArray());
        Assert.All(buttons, button => Assert.False(button.Enabled));
        Assert.Equal(ThumbnailIconKind.Play, buttons[1].Icon);
        Assert.Equal("Play", buttons[1].Tooltip);
        toolbar.Close();
    }

    /// <summary>
    /// Playing shows Pause and enables Stop. Stopped shows Play and disables Stop.
    /// </summary>
    [Fact]
    public void Playing_shows_pause_and_stopped_shows_play()
    {
        var recorded = new RecordingToolbar();
        using var pair = Pair();
        pair.Playlist.Add(Audio("Hymn"));
        var toolbar = new MediaThumbnailToolbar(pair.Player, pair.Playlist, recorded);

        var stopped = recorded.Updates[^1];
        Assert.Equal(ThumbnailIconKind.Play, stopped[1].Icon);
        Assert.Equal("Play", stopped[1].Tooltip);
        Assert.False(stopped[2].Enabled);
        Assert.True(stopped[0].Enabled);
        Assert.True(stopped[1].Enabled);
        Assert.True(stopped[3].Enabled);

        pair.Player.TogglePlayPauseCommand.Execute(null);

        var playing = recorded.Updates[^1];
        Assert.Equal(ThumbnailIconKind.Pause, playing[1].Icon);
        Assert.Equal("Pause", playing[1].Tooltip);
        Assert.True(playing[2].Enabled);

        pair.Player.StopCommand.Execute(null);

        var again = recorded.Updates[^1];
        Assert.Equal(ThumbnailIconKind.Play, again[1].Icon);
        Assert.False(again[2].Enabled);
        toolbar.Close();
    }

    /// <summary>
    /// A held image keeps the Play icon and enables Stop.
    /// </summary>
    [Fact]
    public async Task Held_image_shows_play_and_enables_stop()
    {
        var path = TempImage();
        try
        {
            var recorded = new RecordingToolbar();
            using var pair = Pair();
            var toolbar = new MediaThumbnailToolbar(pair.Player, pair.Playlist, recorded);

            await pair.Playlist.PlayFromLibraryAsync(Image(path));

            var buttons = recorded.Updates[^1];
            Assert.False(pair.Player.IsPlaying);
            Assert.Equal(ThumbnailIconKind.Play, buttons[1].Icon);
            Assert.True(buttons[2].Enabled);
            Assert.True(buttons[0].Enabled);
            toolbar.Close();
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A click runs the matching transport command once. Closing the operator window clears the toolbar.
    /// </summary>
    [Fact]
    public void A_click_runs_that_transport_command_once_and_closing_clears_the_toolbar()
    {
        var recorded = new RecordingToolbar();
        using var pair = Pair();
        pair.Playlist.Add(Audio("One"));
        pair.Playlist.Add(Audio("Two"));
        pair.Playlist.Add(Audio("Three"));
        var toolbar = new MediaThumbnailToolbar(pair.Player, pair.Playlist, recorded);
        pair.Playlist.SelectedItem = pair.Playlist.Items[1];

        recorded.Raise(ThumbnailButtonId.Previous);
        Assert.Equal(0, pair.Session.SelectedIndex);

        recorded.Raise(ThumbnailButtonId.Next);
        Assert.Equal(1, pair.Session.SelectedIndex);

        recorded.Raise(ThumbnailButtonId.PlayPause);
        Assert.Single(pair.Playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        Assert.True(pair.Player.IsPlaying);

        recorded.Raise(ThumbnailButtonId.Stop);
        Assert.Single(pair.Playback.Calls, call => call == "stop");
        Assert.False(pair.Player.IsPlaying);

        toolbar.Close();
        Assert.Equal(1, recorded.Clears);
    }

    /// <summary>
    /// <c>THBN_CLICKED</c> plus one of the four ids maps to that button. Another command, and any other message, do not.
    /// </summary>
    [Fact]
    public void Command_decoder_maps_only_a_thumbnail_click()
    {
        Assert.Equal(0x0111u, ThumbnailCommand.CommandMessage);
        Assert.Equal(0x1800u, ThumbnailCommand.Clicked);

        foreach (var id in new[] { ThumbnailButtonId.Previous, ThumbnailButtonId.PlayPause, ThumbnailButtonId.Stop, ThumbnailButtonId.Next })
        {
            var clicked = ((nuint)ThumbnailCommand.Clicked << 16) | ThumbnailCommand.ShellId(id);
            Assert.Equal(id, ThumbnailCommand.Decode(ThumbnailCommand.CommandMessage, clicked));
            Assert.Null(ThumbnailCommand.Decode(ThumbnailCommand.CommandMessage, ThumbnailCommand.ShellId(id)));
            Assert.Null(ThumbnailCommand.Decode(0x0010, clicked));
        }

        var unknown = ((nuint)ThumbnailCommand.Clicked << 16) | 0x0001;
        Assert.Null(ThumbnailCommand.Decode(ThumbnailCommand.CommandMessage, unknown));
    }

    /// <summary>
    /// The native button is 552 bytes on 64-bit, with the icon pointer aligned to 8 bytes.
    /// </summary>
    [Fact]
    public void Button_struct_is_552_bytes()
    {
        var button = new ThumbButton();
        Assert.Equal(552, Unsafe.SizeOf<ThumbButton>());
        Assert.Equal(0, FieldOffset(ref button, ref button.Mask));
        Assert.Equal(4, FieldOffset(ref button, ref button.Id));
        Assert.Equal(8, FieldOffset(ref button, ref button.Bitmap));
        Assert.Equal(16, FieldOffset(ref button, ref Unsafe.As<nint, uint>(ref button.Icon)));
        Assert.Equal(24, FieldOffset(ref button, ref Unsafe.As<TipText, uint>(ref button.Tip)));
        Assert.Equal(544, FieldOffset(ref button, ref button.Flags));
    }

    private static int FieldOffset(ref ThumbButton button, ref uint field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.As<ThumbButton, byte>(ref button), ref Unsafe.As<uint, byte>(ref field));

    /// <summary>
    /// English and Spanish both have the five taskbar tooltips.
    /// </summary>
    [Fact]
    public void Taskbar_tooltips_exist_in_english_and_spanish()
    {
        var catalog = LanguageCatalogLoader.Load(Path.Combine(RepositoryRoot(), "resources", "Languages.json"));

        Assert.Equal("Previous", catalog["en"]["Tooltip_TaskbarPrevious"]);
        Assert.Equal("Play", catalog["en"]["Tooltip_TaskbarPlay"]);
        Assert.Equal("Pause", catalog["en"]["Tooltip_TaskbarPause"]);
        Assert.Equal("Stop", catalog["en"]["Tooltip_TaskbarStop"]);
        Assert.Equal("Next", catalog["en"]["Tooltip_TaskbarNext"]);
        Assert.Equal("Anterior", catalog["es"]["Tooltip_TaskbarPrevious"]);
        Assert.Equal("Reproducir", catalog["es"]["Tooltip_TaskbarPlay"]);
        Assert.Equal("Pausa", catalog["es"]["Tooltip_TaskbarPause"]);
        Assert.Equal("Detener", catalog["es"]["Tooltip_TaskbarStop"]);
        Assert.Equal("Siguiente", catalog["es"]["Tooltip_TaskbarNext"]);
    }

    private static OperatorPair Pair()
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, playback, new IdleDialogs());
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), session);
        return new OperatorPair(player, playlist, playback, session);
    }

    private static string TempImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47]);
        return path;
    }

    private static MediaFile Image(string path) => new()
    {
        Name = "Slide",
        FilePath = path,
        Type = MediaType.Image
    };

    private static MediaFile Audio(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }

    private sealed class OperatorPair : IDisposable
    {
        public OperatorPair(PlayerViewModel player, PlaylistViewModel playlist, FakePlaybackService playback, PlaylistSession session)
        {
            Player = player;
            Playlist = playlist;
            Playback = playback;
            Session = session;
        }

        public PlayerViewModel Player { get; }

        public PlaylistViewModel Playlist { get; }

        public FakePlaybackService Playback { get; }

        public PlaylistSession Session { get; }

        public void Dispose() => Player.Dispose();
    }

    private sealed class RecordingToolbar : IThumbnailToolbarService
    {
        public List<IReadOnlyList<ThumbnailButton>> Updates { get; } = new();

        public int Clears { get; private set; }

        public event EventHandler<ThumbnailButtonId>? ButtonClicked;

        public void SetButtons(IReadOnlyList<ThumbnailButton> buttons) =>
            Updates.Add(buttons.ToArray());

        public void ClearButtons() => Clears++;

        public void Raise(ThumbnailButtonId id) => ButtonClicked?.Invoke(this, id);
    }

    private sealed class IdleDialogs : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) =>
            Task.FromResult(DialogOutcome.Accept);
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(Action tick)
        {
        }

        public void Stop()
        {
        }
    }
}
