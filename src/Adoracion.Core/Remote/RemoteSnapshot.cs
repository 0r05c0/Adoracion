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
using System.Text.Json;

namespace Adoracion.Core.Remote;

/// <summary>
/// Playback state published to the phone. A held image uses <see cref="Stopped"/>.
/// </summary>
public enum RemotePlaybackState
{
    /// <summary>Gets the stopped state.</summary>
    Stopped,

    /// <summary>Gets the playing state.</summary>
    Playing,

    /// <summary>Gets the paused state. Stop clears the row, so a stopped transport is not paused.</summary>
    Paused
}

/// <summary>
/// One playlist row in a <see cref="RemoteSnapshot"/>. The index is zero-based. The phone adds one when it draws the number.
/// </summary>
public sealed class RemoteRow
{
    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="index">The zero-based position.</param>
    /// <param name="title">The hymn title.</param>
    /// <param name="durationText">The formatted length. An image may leave this empty.</param>
    /// <param name="current">True when this row is the one on the transport.</param>
    public RemoteRow(int index, string title, string durationText, bool current)
    {
        Index = index;
        Title = title ?? string.Empty;
        DurationText = durationText ?? string.Empty;
        Current = current;
    }

    /// <summary>Gets the zero-based position.</summary>
    public int Index { get; }

    /// <summary>Gets the hymn title.</summary>
    public string Title { get; }

    /// <summary>Gets the formatted length.</summary>
    public string DurationText { get; }

    /// <summary>Gets whether this row is the one on the transport.</summary>
    public bool Current { get; }
}

/// <summary>
/// The phone's picture of the transport. Artist and album are absent.
/// </summary>
public sealed class RemoteSnapshot
{
    /// <summary>
    /// Creates a snapshot.
    /// </summary>
    /// <param name="state">Stopped, playing, or paused.</param>
    /// <param name="title">The current row title, or empty when nothing is current.</param>
    /// <param name="positionMs">The playhead in milliseconds.</param>
    /// <param name="durationMs">The item length in milliseconds.</param>
    /// <param name="volume">The transport volume from 0 to 100.</param>
    /// <param name="shuffle">True when the session plays in shuffle order.</param>
    /// <param name="rows">The playlist rows. The list is empty when the session is empty.</param>
    public RemoteSnapshot(
        RemotePlaybackState state,
        string title,
        long positionMs,
        long durationMs,
        int volume,
        bool shuffle,
        IReadOnlyList<RemoteRow> rows)
    {
        State = state;
        Title = title ?? string.Empty;
        PositionMs = positionMs;
        DurationMs = durationMs;
        Volume = volume;
        Shuffle = shuffle;
        Rows = rows ?? Array.Empty<RemoteRow>();
    }

    /// <summary>Gets the playback state.</summary>
    public RemotePlaybackState State { get; }

    /// <summary>Gets the current row title.</summary>
    public string Title { get; }

    /// <summary>Gets the playhead in milliseconds.</summary>
    public long PositionMs { get; }

    /// <summary>Gets the item length in milliseconds.</summary>
    public long DurationMs { get; }

    /// <summary>Gets the transport volume from 0 to 100.</summary>
    public int Volume { get; }

    /// <summary>Gets whether shuffle is on.</summary>
    public bool Shuffle { get; }

    /// <summary>Gets the playlist rows.</summary>
    public IReadOnlyList<RemoteRow> Rows { get; }

    /// <summary>
    /// Writes this snapshot as one JSON object. The object has no artist and no album.
    /// </summary>
    /// <returns>The JSON text.</returns>
    public string ToJson()
    {
        var rows = new Dictionary<string, object?>[Rows.Count];
        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            rows[i] = new Dictionary<string, object?>
            {
                ["index"] = row.Index,
                ["title"] = row.Title,
                ["durationText"] = row.DurationText,
                ["current"] = row.Current
            };
        }

        var document = new Dictionary<string, object?>
        {
            ["state"] = StateText(State),
            ["title"] = Title,
            ["positionMs"] = PositionMs,
            ["durationMs"] = DurationMs,
            ["volume"] = Volume,
            ["shuffle"] = Shuffle,
            ["rows"] = rows
        };
        return JsonSerializer.Serialize(document);
    }

    private static string StateText(RemotePlaybackState state) => state switch
    {
        RemotePlaybackState.Playing => "playing",
        RemotePlaybackState.Paused => "paused",
        _ => "stopped"
    };
}
