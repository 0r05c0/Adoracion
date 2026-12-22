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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;

namespace Adoracion.UITests;

/// <summary>
/// The mini player is a borderless card on the same transport. The audience window stays up.
/// </summary>
public class MiniPlayerTests
{
    /// <summary>
    /// The transport button and the return button both use the picture-in-picture icon. The card is borderless and topmost.
    /// </summary>
    [AvaloniaFact]
    public void Card_is_borderless_and_the_arrows_match()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 1100, Height = 720 };
        main.WirePlaylist(playlist);
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();

        var open = Named<Button>(main, "PART_MiniPlayer");
        var cluster = Assert.IsType<StackPanel>(open.Parent);
        Assert.Equal(cluster.Children.Count - 1, cluster.Children.IndexOf(open));
        Assert.True(SameIcon(open.GetVisualDescendants().OfType<PathIcon>().Single(), "PictureInPictureIcon"));
        Assert.False(card.ShowInTaskbar);

        player.ShowMiniPlayerCommand.Execute(null);
        card.UpdateLayout();
        Assert.Equal("None", card.SystemDecorations.ToString());
        Assert.Equal(WindowDecorations.None, card.WindowDecorations);
        Assert.True(card.Topmost);
        Assert.False(card.CanResize);
        Assert.True(card.ShowInTaskbar);
        Assert.Equal(380, card.Width);
        Assert.True(SameIcon(Named<Button>(card, "PART_Return").GetVisualDescendants().OfType<PathIcon>().Single(), "PictureInPictureIcon"));

        player.ShowOperatorCommand.Execute(null);
        Assert.False(card.ShowInTaskbar);
        main.Close();
    }

    /// <summary>
    /// Opening the card hides the operator window. The return command brings it back. The audience stays visible.
    /// </summary>
    [AvaloniaFact]
    public void Opening_the_card_hides_the_operator_and_leaves_the_audience_up()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        var audience = new MediaWindow { Width = 640, Height = 360 };
        var operatorClosed = 0;
        main.Closed += (_, _) => operatorClosed++;
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        audience.Show();

        player.ShowMiniPlayerCommand.Execute(null);

        Assert.False(main.IsVisible);
        Assert.Equal(0, operatorClosed);
        Assert.True(card.IsVisible);
        Assert.True(card.ShowInTaskbar);
        Assert.True(audience.IsVisible);

        player.ShowOperatorCommand.Execute(null);

        Assert.True(main.IsVisible);
        Assert.False(card.IsVisible);
        Assert.False(card.ShowInTaskbar);
        Assert.True(audience.IsVisible);
        Assert.Equal(0, operatorClosed);
        audience.Shutdown();
        main.Close();
    }

    /// <summary>
    /// Closing the card restores the operator window. Closing the operator window closes the card.
    /// </summary>
    [AvaloniaFact]
    public void Closing_the_card_restores_the_operator_and_closing_the_operator_closes_the_card()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        player.ShowMiniPlayerCommand.Execute(null);

        var cardClosed = 0;
        card.Closed += (_, _) => cardClosed++;
        card.Close();

        Assert.Equal(0, cardClosed);
        Assert.False(player.IsMiniPlayerOpen);
        Assert.True(main.IsVisible);
        Assert.False(card.IsVisible);

        player.ShowMiniPlayerCommand.Execute(null);
        player.ShowOperatorCommand.Execute(null);
        main.Close();

        Assert.Equal(1, cardClosed);
    }

    /// <summary>
    /// An owned settings window hides with the operator window and comes back. It is not closed.
    /// </summary>
    [AvaloniaFact]
    public void Owned_settings_window_hides_and_returns_without_closing()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();

        var disposed = 0;
        var settings = new SettingsWindow { DataContext = new Probe(() => disposed++) };
        var closed = 0;
        settings.Closed += (_, _) => closed++;
        settings.Show(main);
        player.ShowMiniPlayerCommand.Execute(null);

        Assert.False(settings.IsVisible);
        Assert.Equal(0, closed);
        Assert.Equal(0, disposed);

        player.ShowOperatorCommand.Execute(null);

        Assert.True(settings.IsVisible);
        Assert.Equal(0, closed);
        Assert.Equal(0, disposed);
        Assert.Same(settings, Assert.Single(main.OwnedWindows));
        settings.Close();
        main.Close();
    }

    /// <summary>
    /// A row shows the index, the title, and the duration. The playing row shows bars. The controls sit in order.
    /// </summary>
    [AvaloniaFact]
    public async Task Rows_show_the_title_and_the_playing_mark()
    {
        var (player, playlist, playback) = Pair();
        playlist.Add(Song("Holy", "3:10"));
        await playlist.PlayFromLibraryAsync(Song("Worthy", "4:03"));
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        var calls = playback.Calls.Count;
        player.ShowMiniPlayerCommand.Execute(null);
        card.UpdateLayout();
        Assert.Equal(calls, playback.Calls.Count);

        var rows = Named<ListBox>(card, "PART_Rows");
        var quiet = rows.ContainerFromIndex(0)!;
        Assert.Equal("Holy", Text(quiet, "Holy"));
        Assert.Equal("3:10", Text(quiet, "3:10"));
        Assert.True(quiet.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "1").IsVisible);
        Assert.False(Mark(quiet).IsVisible);

        var playing = rows.ContainerFromIndex(1)!;
        Assert.Equal("Worthy", Text(playing, "Worthy"));
        Assert.Equal("4:03", Text(playing, "4:03"));
        Assert.False(playing.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "2").IsVisible);
        var mark = Mark(playing);
        Assert.True(mark.IsVisible);
        Assert.Equal(3, mark.GetVisualDescendants().OfType<Border>().Count(border => border.Classes.Contains("mini-level-bar")));
        Assert.Equal("Worthy", Named<TextBlock>(card, "PART_NowPlaying").Text);

        var names = new[] { "PART_Return", "PART_Previous", "PART_PlayPause", "PART_Next", "PART_Shuffle" };
        var buttons = names.Select(name => Named<Control>(card, name)).ToList();
        Assert.Equal(names, buttons.OrderBy(button => button.Bounds.X).Select(button => button.Name).ToArray());
        var shuffle = Named<ToggleButton>(card, "PART_Shuffle");
        shuffle.IsChecked = true;
        Assert.True(playlist.IsShuffleOn);

        var theme = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Adoracion.App", "Themes", "DarkTheme.axaml"));
        var start = theme.IndexOf("x:Key=\"MiniPlayerTheme\"", StringComparison.Ordinal);
        var end = theme.IndexOf("</ControlTheme>", start, StringComparison.Ordinal);
        var block = theme[start..end];
        Assert.DoesNotContain("Artist", block, StringComparison.Ordinal);
        Assert.DoesNotContain("Album", block, StringComparison.Ordinal);
        main.Close();
    }

    /// <summary>
    /// A machine above the low-RAM line uses the glass fill and asks for a blurred window. A 4 GB machine keeps the solid card.
    /// </summary>
    [AvaloniaFact]
    public void Glass_background_follows_the_memory_line()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        player.ShowMiniPlayerCommand.Execute(null);
        card.UpdateLayout();

        var chrome = Named<Border>(card, "PART_Chrome");
        var solid = Assert.IsAssignableFrom<ISolidColorBrush>(Application.Current!.FindResource("PanelBackground"));
        var glass = Assert.IsAssignableFrom<ISolidColorBrush>(card.FindResource("MiniPlayerGlassBackground"));

        card.UseAvailableMemory(4L * 1024 * 1024 * 1024);
        card.UpdateLayout();
        Assert.False(Named<MiniPlayer>(card, "Card").UsesGlass);
        var solidFill = Assert.IsAssignableFrom<ISolidColorBrush>(chrome.Background);
        Assert.Equal(solid.Color, solidFill.Color);
        Assert.Equal(1, solidFill.Opacity);
        Assert.DoesNotContain(WindowTransparencyLevel.AcrylicBlur, card.TransparencyLevelHint);

        card.UseAvailableMemory(8L * 1024 * 1024 * 1024);
        card.UpdateLayout();
        Assert.True(Named<MiniPlayer>(card, "Card").UsesGlass);
        var glassFill = Assert.IsAssignableFrom<ISolidColorBrush>(chrome.Background);
        Assert.Equal(glass.Color, glassFill.Color);
        Assert.Equal(glass.Opacity, glassFill.Opacity);
        Assert.True(glass.Opacity < 1);
        Assert.Contains(WindowTransparencyLevel.AcrylicBlur, card.TransparencyLevelHint);
        main.Close();
    }

    /// <summary>
    /// The miniature setting shows the preview on the card. Turning it off hides that preview.
    /// </summary>
    [AvaloniaFact]
    public void Preview_follows_the_miniature_setting()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        player.ShowMiniPlayerCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        card.UpdateLayout();

        var preview = Named<Border>(card, "PART_Preview");
        Assert.True(player.ShowMiniature);
        Assert.True(preview.IsEffectivelyVisible);
        Assert.True(preview.Bounds.Width > 200, $"preview width {preview.Bounds.Width}");
        Assert.True(preview.Bounds.Height > 100, $"preview height {preview.Bounds.Height}");

        var pixels = new byte[64 * 36 * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = 40;
            pixels[index + 1] = 80;
            pixels[index + 2] = 160;
            pixels[index + 3] = 255;
        }

        card.ShowPreviewFrame(new VideoFrame(64, 36, 64 * 4, pixels));
        var surface = preview.GetVisualDescendants().OfType<VideoSurface>().Single();
        Assert.True(surface.HasFrame);

        var tall = card.Bounds.Height;
        player.ShowMiniature = false;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        card.UpdateLayout();
        Assert.False(preview.IsEffectivelyVisible);
        Assert.True(card.Bounds.Height < tall, $"card height {card.Bounds.Height} stayed {tall}");

        player.ShowMiniature = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        card.UpdateLayout();
        Assert.True(preview.IsEffectivelyVisible);
        main.Close();
    }

    /// <summary>
    /// The card clips the preview to the rounded chrome, so the top corners are cut with the card.
    /// </summary>
    [AvaloniaFact]
    public void Preview_corners_follow_the_card_radius()
    {
        var (player, playlist, _) = Pair();
        var main = new MainWindow { DataContext = player, Width = 900, Height = 600 };
        var card = new MiniPlayerWindow();
        card.Attach(main, player, playlist, hotkeys: null);
        main.Show();
        player.ShowMiniPlayerCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        card.UpdateLayout();

        var chrome = Named<Border>(card, "PART_Chrome");
        var clip = Assert.IsType<RectangleGeometry>(chrome.Clip);
        Assert.Equal(chrome.CornerRadius.TopLeft, clip.RadiusX);
        Assert.Equal(chrome.CornerRadius.TopLeft, clip.RadiusY);
        Assert.Equal(new Rect(chrome.Bounds.Size), clip.Rect);
        Assert.True(chrome.CornerRadius.TopLeft > 0);
        Assert.True(Named<Border>(card, "PART_Preview").IsEffectivelyVisible);
        main.Close();
    }

    private static string Text(Control row, string value) =>
        row.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == value).Text!;

    private static Control Mark(Control row) =>
        row.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Children.OfType<Border>().Any(border => border.Classes.Contains("mini-level-bar")));

    private static (PlayerViewModel Player, PlaylistViewModel Playlist, RecordingPlayback Playback) Pair()
    {
        var playback = new RecordingPlayback();
        var session = new PlaylistSession();
        var playlist = new PlaylistViewModel(session, playback, new IdleDialog());
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), session);
        return (player, playlist, playback);
    }

    private static MediaFile Song(string name, string duration) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio,
        Duration = duration
    };

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static bool SameIcon(PathIcon icon, string key)
    {
        var expected = Application.Current!.FindResource(key);
        return ReferenceEquals(icon.Data, expected) || Equals(icon.Data, expected);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root.");
    }

    private sealed class Probe : IDisposable
    {
        private readonly Action _dispose;

        public Probe(Action dispose) => _dispose = dispose;

        public void Dispose() => _dispose();
    }

    private sealed class RecordingPlayback : IPlaybackService
    {
        public List<string> Calls { get; } = new();

        public bool IsPlaying { get; private set; }

        public event EventHandler? PlaybackStateChanged;

        public Task PlayAsync(string filePath, CancellationToken token = default)
        {
            Calls.Add("play:" + filePath);
            IsPlaying = true;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public void TogglePlayPause() => Calls.Add("toggle");

        public void Stop() => Calls.Add("stop");

        public void SetVolume(int volume) => Calls.Add("volume:" + volume);

        public long GetTime() => 0;

        public void SetTime(long time) => Calls.Add("seek:" + time);

        public long GetDuration() => 0;

        public void Dispose()
        {
        }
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

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }
}
