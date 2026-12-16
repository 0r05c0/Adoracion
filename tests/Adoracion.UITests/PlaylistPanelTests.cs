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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
    /// The type icon and duration text line up with their column headers.
    /// </summary>
    [AvaloniaFact]
    public void Type_and_duration_line_up_with_the_headers()
    {
        var session = new PlaylistSession();
        session.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp4", Type = MediaType.Video, Duration = "02:20" });
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        var view = new PlaylistView { DataContext = viewModel, Width = 640, Height = 320 };
        var window = new Window { Content = view, Width = 640, Height = 320 };
        window.Show();
        window.UpdateLayout();
        window.UpdateLayout();

        var headerGrid = view.FindControl<Grid>("PlaylistHeaderGrid")!;
        var typeHeaderCell = headerGrid.Children[2];
        var durationHeaderCell = headerGrid.Children[3];
        var list = view.FindControl<ListBox>("PlaylistItems")!;
        var row = list.ContainerFromIndex(0)!;
        var rowGrid = row.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("playlist-row"))
            .Child as Grid;
        Assert.NotNull(rowGrid);
        Assert.InRange(rowGrid.Bounds.Width - headerGrid.Bounds.Width, -1, 1);

        var typeIcon = row.GetVisualDescendants().OfType<Avalonia.Controls.PathIcon>()
            .First(icon => ReferenceEquals(icon.Data, Application.Current!.FindResource("ClapperboardIcon")));
        var durationText = row.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "02:20");

        var typeHeaderLeft = typeHeaderCell.TranslatePoint(default, view)!.Value.X;
        var typeHeaderRight = typeHeaderLeft + typeHeaderCell.Bounds.Width;
        var typeIconCenter = typeIcon.TranslatePoint(new Point(typeIcon.Bounds.Width / 2, 0), view)!.Value.X;
        Assert.InRange(typeIconCenter, typeHeaderLeft - 1, typeHeaderRight + 1);

        var durationLeft = durationText.TranslatePoint(default, view)!.Value.X;
        var durationHeaderLeft = durationHeaderCell.TranslatePoint(default, view)!.Value.X;
        Assert.InRange(durationLeft - durationHeaderLeft, -1, 1);
        window.Close();
    }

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

    /// <summary>
    /// The playing row hides its index and shows the three animated bars. A quiet row keeps the index.
    /// </summary>
    [AvaloniaFact]
    public async Task Playing_row_shows_the_animated_mark()
    {
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        viewModel.Add(File("Holy"));
        var view = new PlaylistView { DataContext = viewModel, Width = 480, Height = 320 };
        var window = new Window { Content = view, Width = 480, Height = 320 };
        window.Show();

        var list = view.FindControl<ListBox>("PlaylistItems")!;
        var quiet = list.ContainerFromIndex(0)!;
        Assert.True(quiet.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "1").IsVisible);
        Assert.False(Mark(quiet).IsVisible);

        await viewModel.PlayFromLibraryAsync(File("Holy"));
        window.UpdateLayout();

        var playing = list.ContainerFromIndex(0)!;
        Assert.False(playing.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "1").IsVisible);
        var mark = Mark(playing);
        Assert.True(mark.IsVisible);
        var bars = mark.GetVisualDescendants().OfType<Border>().ToList();
        Assert.Equal(3, bars.Count);
        Assert.Contains(bars, border => border.Classes.Contains("a"));
        Assert.Contains(bars, border => border.Classes.Contains("b"));
        Assert.Contains(bars, border => border.Classes.Contains("c"));
        window.Close();
    }

    /// <summary>
    /// Dragging a row onto another row reorders the playlist. A click does not.
    /// </summary>
    [AvaloniaFact]
    public void Dragging_a_row_reorders_the_playlist()
    {
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.Add(File("Amen"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        session.BeginPlayback(0);
        var start = RowCenter(list, 0, window);
        var end = RowCenter(list, 2, window);
        Drag(list, window, start, end);

        Assert.Equal(new[] { "Worthy", "Amen", "Holy" }, Titles(viewModel));
        Assert.Equal("Holy", session.NowPlaying?.File.Name);

        Drag(list, window, start, start);
        Assert.Equal(new[] { "Worthy", "Amen", "Holy" }, Titles(viewModel));
        window.Close();
    }

    /// <summary>
    /// A double-click starts that row. A single click, including a second one, does not.
    /// </summary>
    [AvaloniaFact]
    public void Double_click_plays_that_row_and_a_single_click_does_not()
    {
        var playback = new RecordingPlayback();
        var viewModel = new PlaylistViewModel(new PlaylistSession(), playback, new IdleDialog(), fileExists: _ => true);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        Click(list, window, RowCenter(list, 1, window), 1);
        Click(list, window, RowCenter(list, 1, window), 1);
        Assert.Empty(playback.Plays);

        Click(list, window, RowCenter(list, 1, window), 2);
        Assert.Equal(new[] { "play:worthy.mp3" }, playback.Plays);
        window.UpdateLayout();

        Click(list, window, RowCenter(list, 0, window), 1);
        Assert.Equal(new[] { "play:worthy.mp3" }, playback.Plays);
        Assert.Equal(1, viewModel.Session.NowPlayingIndex);
        window.Close();
    }

    /// <summary>
    /// The star and the remove button keep their own clicks. They do not start the row.
    /// </summary>
    [AvaloniaFact]
    public void Double_click_on_the_star_or_remove_button_does_not_play()
    {
        var playback = new RecordingPlayback();
        var viewModel = new PlaylistViewModel(new PlaylistSession(), playback, new IdleDialog(), fileExists: _ => true);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        var row = list.ContainerFromIndex(0)!;
        Click(RowButton(row, viewModel.ToggleFavoriteCommand), window, 2);
        Click(RowButton(row, viewModel.RemoveRowCommand), window, 2);

        Assert.Empty(playback.Plays);
        window.Close();
    }

    /// <summary>
    /// A drag that moves the pointer reorders the row and does not start it.
    /// </summary>
    [AvaloniaFact]
    public void A_drag_does_not_play()
    {
        var playback = new RecordingPlayback();
        var viewModel = new PlaylistViewModel(new PlaylistSession(), playback, new IdleDialog(), fileExists: _ => true);
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.Add(File("Amen"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        Drag(list, window, RowCenter(list, 0, window), RowCenter(list, 2, window), clickCount: 2);

        Assert.Empty(playback.Plays);
        Assert.Equal(new[] { "Worthy", "Amen", "Holy" }, Titles(viewModel));
        window.Close();
    }

    /// <summary>
    /// While a row is moving, that row fades and an empty slot opens where it will land.
    /// </summary>
    [AvaloniaFact]
    public void Dragging_fades_the_row_and_opens_a_gap()
    {
        var viewModel = new PlaylistViewModel(new PlaylistSession(), new IdlePlayback(), new IdleDialog());
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.Add(File("Amen"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        var down = Hold(list, window, RowCenter(list, 0, window), RowCenter(list, 2, window));
        var moving = Assert.IsAssignableFrom<ListBoxItem>(list.ContainerFromIndex(0));
        var landing = Assert.IsAssignableFrom<ListBoxItem>(list.ContainerFromIndex(2));
        Assert.Contains("dragging", moving.Classes);
        Assert.True(moving.Opacity < 1);
        Assert.True(landing.Margin.Bottom > 0);
        Assert.False(view.FindControl<Border>("DropLine")!.IsVisible);

        Release(list, window, down, RowCenter(list, 2, window));
        window.UpdateLayout();
        Assert.Equal(new[] { "Worthy", "Amen", "Holy" }, Titles(viewModel));
        Assert.DoesNotContain(list.GetRealizedContainers().OfType<ListBoxItem>(), row => row.Classes.Contains("dragging") || row.Margin != default);

        var up = Hold(list, window, RowCenter(list, 2, window), RowCenter(list, 0, window));
        Assert.True(Assert.IsAssignableFrom<ListBoxItem>(list.ContainerFromIndex(0)).Margin.Top > 0);
        Assert.Contains("dragging", Assert.IsAssignableFrom<ListBoxItem>(list.ContainerFromIndex(2)).Classes);
        Release(list, window, up, RowCenter(list, 0, window));
        Assert.Equal(new[] { "Holy", "Worthy", "Amen" }, Titles(viewModel));
        window.Close();
    }

    /// <summary>
    /// A press that starts on the remove button does not reorder the other rows.
    /// </summary>
    [AvaloniaFact]
    public void Dragging_from_the_remove_button_does_not_reorder()
    {
        var viewModel = new PlaylistViewModel(new PlaylistSession(), new IdlePlayback(), new IdleDialog());
        viewModel.Add(File("Holy"));
        viewModel.Add(File("Worthy"));
        viewModel.Add(File("Amen"));
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 360 };
        window.Show();
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("PlaylistItems");
        Assert.NotNull(list);
        var button = list.ContainerFromIndex(0)!.GetVisualDescendants().OfType<Button>()
            .Single(candidate => candidate.Command == viewModel.RemoveRowCommand);
        var start = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        Drag(button, window, start, RowCenter(list, 2, window));

        var remaining = viewModel.Items.Select(item => item.Title).ToArray();
        Assert.True(remaining is ["Holy", "Worthy", "Amen"] or ["Worthy", "Amen"]);
        window.Close();
    }

    private static void Click(Control origin, Window window, Point at, int clickCount)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        origin.RaiseEvent(new PointerPressedEventArgs(
            origin,
            pointer,
            window,
            at,
            1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None,
            clickCount));
        Release(origin, window, pointer, at);
    }

    private static void Click(Control origin, Window window, int clickCount)
    {
        var at = origin.TranslatePoint(new Point(origin.Bounds.Width / 2, origin.Bounds.Height / 2), window)!.Value;
        Click(origin, window, at, clickCount);
    }

    private static Button RowButton(Control row, object command) =>
        row.GetVisualDescendants().OfType<Button>().Single(candidate => ReferenceEquals(candidate.Command, command));

    private static void Drag(Control origin, Window window, Point start, Point end, int clickCount = 1)
    {
        var pointer = Hold(origin, window, start, end, clickCount);
        Release(origin, window, pointer, end);
    }

    private static Pointer Hold(Control origin, Window window, Point start, Point end, int clickCount = 1)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        origin.RaiseEvent(new PointerPressedEventArgs(
            origin,
            pointer,
            window,
            start,
            1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None,
            clickCount));
        origin.RaiseEvent(new PointerEventArgs(
            InputElement.PointerMovedEvent,
            origin,
            pointer,
            window,
            end,
            2,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
            KeyModifiers.None));
        return pointer;
    }

    private static void Release(Control origin, Window window, Pointer pointer, Point end)
    {
        origin.RaiseEvent(new PointerReleasedEventArgs(
            origin,
            pointer,
            window,
            end,
            3,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None,
            MouseButton.Left));
    }

    private static Point RowCenter(ListBox list, int index, Window window)
    {
        var row = Assert.IsAssignableFrom<ListBoxItem>(list.ContainerFromIndex(index));
        return row.TranslatePoint(new Point(24, row.Bounds.Height / 2), window)!.Value;
    }

    private static StackPanel Mark(Control row) =>
        row.GetVisualDescendants().OfType<StackPanel>().Single(panel =>
            panel.GetVisualDescendants().OfType<Border>().Any(border => border.Classes.Contains("mini-level-bar")));

    private static MediaFile File(string name) => new()
    {
        Name = name,
        FilePath = name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static string[] Titles(PlaylistViewModel viewModel) =>
        viewModel.Items.Select(item => item.Title).ToArray();

    private sealed class RecordingPlayback : IPlaybackService
    {
        public List<string> Plays { get; } = [];

        public bool IsPlaying { get; private set; }

        public event EventHandler? PlaybackStateChanged;

        public Task PlayAsync(string filePath, CancellationToken token = default)
        {
            Plays.Add("play:" + filePath);
            IsPlaying = true;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public void TogglePlayPause()
        {
        }

        public void Stop() => IsPlaying = false;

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
