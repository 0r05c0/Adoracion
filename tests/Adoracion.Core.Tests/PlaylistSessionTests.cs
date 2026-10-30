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
/// Checks playlist editing and the navigation rules.
/// </summary>
public class PlaylistSessionTests
{
    /// <summary>
    /// Insert, remove, and reorder renumber the rows. Clear leaves the session empty.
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
        Assert.Equal(new[] { 1, 2, 3 }, session.Items.Select(entry => entry.Index).ToArray());

        session.RemoveAt(1);
        Assert.Equal(new[] { "b", "a" }, Names(session));
        Assert.Equal(new[] { 1, 2 }, session.Items.Select(entry => entry.Index).ToArray());

        session.Clear();
        Assert.Empty(session.Items);
        Assert.Equal(-1, session.NowPlayingIndex);
    }

    /// <summary>
    /// A single item can be marked missing, and an empty session stays stopped.
    /// </summary>
    [Fact]
    public void Single_item_missing_flag_and_empty_session()
    {
        var session = new PlaylistSession();
        session.Next();
        session.Previous();
        session.EndOfTrack();
        session.Shuffle(_ => 0);
        Assert.Equal(-1, session.NowPlayingIndex);

        var file = File("only");
        session.Insert(file);
        session.MarkMissing(0);

        Assert.True(file.IsMissing);
        session.Select(0);
        session.Next();
        Assert.Equal(0, session.NowPlayingIndex);
        session.EndOfTrack();
        Assert.Equal(-1, session.NowPlayingIndex);
    }

    /// <summary>
    /// Next wraps, end of track stops, and Previous wraps.
    /// </summary>
    [Fact]
    public void Next_wraps_end_of_track_stops_and_previous_wraps()
    {
        var session = Three();
        session.Select(2);
        session.Next();
        Assert.Equal(0, session.NowPlayingIndex);

        session.Select(2);
        session.EndOfTrack();
        Assert.Equal(-1, session.NowPlayingIndex);
        Assert.Null(session.NowPlaying);

        session.Select(1);
        session.EndOfTrack();
        Assert.Equal(2, session.NowPlayingIndex);

        session.Select(0);
        session.Previous();
        Assert.Equal(2, session.NowPlayingIndex);
    }

    /// <summary>
    /// A random source that returns the current index still lands on a different item.
    /// </summary>
    [Fact]
    public void Shuffle_skips_the_current_index()
    {
        var session = Three();
        session.Select(1);

        session.Shuffle(_ => 1);

        Assert.NotEqual(1, session.NowPlayingIndex);
        Assert.Equal(2, session.NowPlayingIndex);

        session.Shuffle(_ => 0);
        Assert.Equal(0, session.NowPlayingIndex);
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
