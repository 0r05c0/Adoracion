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

using Adoracion.Core.Media;
using Adoracion.Core.Playlists;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks playlist editing and the story 37 navigation rules.
/// </summary>
public class PlaylistSessionTests
{
    /// <summary>
    /// Insert, remove, and reorder renumber the rows. Clear leaves the session empty when stopped.
    /// </summary>
    [Fact]
    public void Insert_remove_reorder_and_clear()
    {
        var session = new PlaylistSession();
        Assert.Empty(session.Items);
        Assert.Equal(-1, session.NowPlayingIndex);

        session.Insert(File("a"));
        session.Insert(File("b"));
        session.Insert(File("c"), 0);

        Assert.Equal(new[] { "c", "a", "b" }, Names(session));
        Assert.Equal(new[] { 1, 2, 3 }, session.Items.Select(entry => entry.Index).ToArray());

        session.Move(2, 0);
        Assert.Equal(new[] { "b", "c", "a" }, Names(session));

        session.RemoveAt(1);
        Assert.Equal(new[] { "b", "a" }, Names(session));

        session.Clear();
        Assert.Empty(session.Items);
        Assert.Equal(-1, session.NowPlayingIndex);
    }

    /// <summary>
    /// Append once ignores a duplicate path.
    /// </summary>
    [Fact]
    public void Append_once_skips_duplicates()
    {
        var session = new PlaylistSession();
        var file = File("a");

        Assert.True(session.AppendOnce(file));
        Assert.False(session.AppendOnce(file));
        Assert.Single(session.Items);
    }

    /// <summary>
    /// Play from the library jumps to an existing row instead of duplicating it.
    /// </summary>
    [Fact]
    public void Play_from_library_jumps_to_an_existing_row()
    {
        var session = new PlaylistSession();
        var first = File("a");
        session.AppendOnce(first);
        session.AppendOnce(File("b"));

        var index = session.PlayFromLibrary(first);

        Assert.Equal(0, index);
        Assert.Equal(0, session.NowPlayingIndex);
        Assert.Equal(2, session.Items.Count);
    }

    /// <summary>
    /// Stop keeps the selected row. Transport play can start a different selection later.
    /// </summary>
    [Fact]
    public void Stop_keeps_selection_and_play_respects_a_new_click()
    {
        var session = Three();
        session.SelectRow(1);
        session.BeginPlayback(1);
        session.StopPlayback();

        Assert.Equal(-1, session.NowPlayingIndex);
        Assert.Equal(1, session.SelectedIndex);

        session.SelectRow(2);
        Assert.Equal(2, session.ResolveTransportPlayIndex());
    }

    /// <summary>
    /// Next while stopped moves the selection and does not wrap at the last row.
    /// </summary>
    [Fact]
    public void Next_while_stopped_moves_selection_without_wrap()
    {
        var session = Three();
        session.SelectRow(2);
        session.Next(isPlaying: false);
        Assert.Equal(2, session.SelectedIndex);

        session.SelectRow(0);
        session.Next(isPlaying: false);
        Assert.Equal(1, session.SelectedIndex);
    }

    /// <summary>
    /// Previous while stopped wraps from the first row to the last.
    /// </summary>
    [Fact]
    public void Previous_while_stopped_wraps_at_the_first_row()
    {
        var session = Three();
        session.SelectRow(0);
        session.Previous(isPlaying: false);
        Assert.Equal(2, session.SelectedIndex);
    }

    /// <summary>
    /// Next at the last row stops instead of wrapping. A single row does nothing.
    /// </summary>
    [Fact]
    public void Next_at_the_last_row_stops_and_a_single_row_is_ignored()
    {
        var session = Three();
        session.BeginPlayback(2);
        session.Next(isPlaying: true);
        Assert.Equal(-1, session.NowPlayingIndex);

        var single = new PlaylistSession();
        single.Insert(File("only"));
        single.BeginPlayback(0);
        single.Next(isPlaying: true);
        Assert.Equal(0, single.NowPlayingIndex);
    }

    /// <summary>
    /// End of track at the last row stops. Earlier rows advance.
    /// </summary>
    [Fact]
    public void End_of_track_stops_on_the_last_row()
    {
        var session = Three();
        session.BeginPlayback(2);
        session.EndOfTrack();
        Assert.Equal(-1, session.NowPlayingIndex);

        session.BeginPlayback(1);
        session.EndOfTrack();
        Assert.Equal(2, session.NowPlayingIndex);
    }

    /// <summary>
    /// Shuffle keeps the playing row first, so Next starts another row instead of stopping.
    /// </summary>
    [Fact]
    public void Shuffle_keeps_the_playing_row_and_next_continues()
    {
        var session = Three();
        session.BeginPlayback(0);
        session.SetShuffleEnabled(true, _ => 0);

        Assert.Equal(0, session.ShuffleOrder[0]);
        Assert.Equal(0, session.ShuffleCursor);

        session.Next(isPlaying: true);

        Assert.NotEqual(-1, session.NowPlayingIndex);
        Assert.NotEqual(0, session.NowPlayingIndex);
        Assert.Equal(session.NowPlayingIndex, session.SelectedIndex);
    }

    /// <summary>
    /// Rows started from the library stay in the shuffle walk, and Next does not stop on the newest row.
    /// </summary>
    [Fact]
    public void Playing_rows_while_shuffle_is_on_leaves_a_next_row()
    {
        var session = new PlaylistSession();
        session.SetShuffleEnabled(true, _ => 0);
        session.PlayFromLibrary(File("a"));
        session.PlayFromLibrary(File("b"));
        session.PlayFromLibrary(File("c"));

        Assert.Equal(3, session.ShuffleOrder.Count);
        Assert.Equal(new[] { 0, 1, 2 }, session.ShuffleOrder.OrderBy(index => index).ToArray());

        session.Next(isPlaying: true);

        Assert.NotEqual(-1, session.NowPlayingIndex);
        Assert.NotEqual("c", session.NowPlaying!.File.Name);
    }

    /// <summary>
    /// Next after the last shuffled row builds a new order and keeps playing.
    /// </summary>
    [Fact]
    public void Next_after_the_last_shuffle_row_starts_a_new_order()
    {
        var session = Three();
        session.BeginPlayback(0);
        session.SetShuffleEnabled(true, _ => 0);
        var firstOrder = session.ShuffleOrder.ToArray();

        session.Next(isPlaying: true);
        session.Next(isPlaying: true);
        Assert.Equal(firstOrder[^1], session.NowPlayingIndex);

        session.Next(isPlaying: true);

        Assert.NotEqual(-1, session.NowPlayingIndex);
        Assert.NotEqual(firstOrder[^1], session.NowPlayingIndex);
        Assert.Equal(session.NowPlayingIndex, session.ShuffleOrder[1]);
    }

    /// <summary>
    /// The track ending on the last shuffled row stops. Only the Next click starts a new order.
    /// </summary>
    [Fact]
    public void End_of_track_on_the_last_shuffle_row_stops()
    {
        var session = Three();
        session.BeginPlayback(0);
        session.SetShuffleEnabled(true, _ => 0);
        session.Next(isPlaying: true);
        session.Next(isPlaying: true);

        session.EndOfTrack();

        Assert.Equal(-1, session.NowPlayingIndex);
    }

    /// <summary>
    /// Shuffle Next and Previous walk one order. Previous undoes Next.
    /// </summary>
    [Fact]
    public void Shuffle_next_and_previous_share_one_order()
    {
        var session = Three();
        session.SetShuffleEnabled(true, upper => 0);
        session.BeginPlayback(session.ShuffleOrder[0]);

        var first = session.NowPlayingIndex;
        session.Next(isPlaying: true);
        var second = session.NowPlayingIndex;
        Assert.NotEqual(first, second);

        session.Previous(isPlaying: true);
        Assert.Equal(first, session.NowPlayingIndex);
    }

    /// <summary>
    /// A file appended while shuffle is on lands in a remaining shuffle slot.
    /// </summary>
    [Fact]
    public void Append_while_shuffle_on_inserts_into_remaining_slots()
    {
        var session = Three();
        session.SetShuffleEnabled(true, upper => 0);
        session.BeginPlayback(0);
        var before = session.ShuffleOrder.Count;

        session.AppendOnce(File("d"), _ => 0);

        Assert.Equal(before + 1, session.ShuffleOrder.Count);
        Assert.Contains(3, session.ShuffleOrder);
    }

    /// <summary>
    /// Dragging the playing row keeps the same file playing.
    /// </summary>
    [Fact]
    public void Moving_the_playing_row_keeps_the_same_file()
    {
        var session = Three();
        session.BeginPlayback(1);
        var playing = session.NowPlaying!.File.Name;

        session.Move(1, 0);

        Assert.Equal(playing, session.NowPlaying!.File.Name);
        Assert.Equal(0, session.NowPlayingIndex);
    }

    /// <summary>
    /// Removing the playing row stops playback.
    /// </summary>
    [Fact]
    public void Removing_the_playing_row_stops()
    {
        var session = Three();
        session.BeginPlayback(1);
        session.RemoveAt(1);
        Assert.Equal(-1, session.NowPlayingIndex);
    }

    /// <summary>
    /// Clear while stopped empties the list. Clear while playing keeps the playing row.
    /// </summary>
    [Fact]
    public void Clear_respects_playback_state()
    {
        var session = Three();
        session.Clear();
        Assert.Empty(session.Items);

        session = Three();
        session.BeginPlayback(1);
        session.Clear();
        Assert.Single(session.Items);
        Assert.Equal("b", session.Items[0].File.Name);
        Assert.Equal(0, session.NowPlayingIndex);
    }

    /// <summary>
    /// Transport play with shuffle starts the first shuffle row when nothing is selected.
    /// </summary>
    [Fact]
    public void Transport_play_uses_shuffle_order_when_nothing_is_selected()
    {
        var session = Three();
        session.SetShuffleEnabled(true, upper => 0);

        var index = session.ResolveTransportPlayIndex();

        Assert.Equal(session.ShuffleOrder[0], index);
    }

    private static PlaylistSession Three()
    {
        var session = new PlaylistSession();
        session.Insert(File("a"));
        session.Insert(File("b"));
        session.Insert(File("c"));
        return session;
    }

    private static MediaFile File(string name) => new() { Name = name, FilePath = name + ".mp3" };

    private static string[] Names(PlaylistSession session) =>
        session.Items.Select(entry => entry.File.Name ?? string.Empty).ToArray();
}
