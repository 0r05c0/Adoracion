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
using System.Text;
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
/// One library file in a <see cref="RemoteLibraryTab"/>. The index is zero-based inside that tab.
/// </summary>
public sealed class RemoteLibraryFile
{
    /// <summary>
    /// Creates a library file row.
    /// </summary>
    /// <param name="index">The zero-based position in the tab.</param>
    /// <param name="title">The file title.</param>
    /// <param name="durationText">The formatted length when known.</param>
    public RemoteLibraryFile(int index, string title, string durationText)
    {
        Index = index;
        Title = title ?? string.Empty;
        DurationText = durationText ?? string.Empty;
    }

    /// <summary>Gets the zero-based position in the tab.</summary>
    public int Index { get; }

    /// <summary>Gets the file title.</summary>
    public string Title { get; }

    /// <summary>Gets the formatted length.</summary>
    public string DurationText { get; }
}

/// <summary>
/// One library tab published to the phone search UI.
/// </summary>
public sealed class RemoteLibraryTab
{
    /// <summary>
    /// Creates a tab.
    /// </summary>
    /// <param name="id">A stable id such as <c>hymns</c>, <c>favorites</c>, <c>usb</c>, or <c>folder:0</c>.</param>
    /// <param name="title">The label shown on the phone.</param>
    /// <param name="files">The files in this tab.</param>
    public RemoteLibraryTab(string id, string title, IReadOnlyList<RemoteLibraryFile> files)
    {
        Id = id ?? string.Empty;
        Title = title ?? string.Empty;
        Files = files ?? Array.Empty<RemoteLibraryFile>();
    }

    /// <summary>Gets the stable tab id.</summary>
    public string Id { get; }

    /// <summary>Gets the label shown on the phone.</summary>
    public string Title { get; }

    /// <summary>Gets the files in this tab.</summary>
    public IReadOnlyList<RemoteLibraryFile> Files { get; }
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
    /// <param name="tabs">The library tabs for phone search. Empty when the library is not wired.</param>
    /// <param name="playlists">Saved playlist names for the phone open-playlist list.</param>
    /// <param name="includeRows">False when this update is only the playhead and transport. The phone keeps the rows it already has.</param>
    /// <param name="includeLibrary">False when the library tabs and saved playlists did not change. The phone keeps the lists it already has.</param>
    public RemoteSnapshot(
        RemotePlaybackState state,
        string title,
        long positionMs,
        long durationMs,
        int volume,
        bool shuffle,
        IReadOnlyList<RemoteRow> rows,
        IReadOnlyList<RemoteLibraryTab>? tabs = null,
        IReadOnlyList<string>? playlists = null,
        bool includeRows = true,
        bool includeLibrary = true)
    {
        State = state;
        Title = title ?? string.Empty;
        PositionMs = positionMs;
        DurationMs = durationMs;
        Volume = volume;
        Shuffle = shuffle;
        Rows = rows ?? Array.Empty<RemoteRow>();
        Tabs = tabs ?? Array.Empty<RemoteLibraryTab>();
        Playlists = playlists ?? Array.Empty<string>();
        IncludeRows = includeRows;
        IncludeLibrary = includeLibrary;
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

    /// <summary>Gets the library tabs for phone search.</summary>
    public IReadOnlyList<RemoteLibraryTab> Tabs { get; }

    /// <summary>Gets the saved playlist names for the phone open-playlist list.</summary>
    public IReadOnlyList<string> Playlists { get; }

    /// <summary>Gets whether this update carries the playlist rows.</summary>
    public bool IncludeRows { get; }

    /// <summary>Gets whether this update carries the library tabs and the saved playlist names.</summary>
    public bool IncludeLibrary { get; }

    /// <summary>
    /// Builds a playhead update. Rows, tabs, and saved playlists stay on the phone until they change.
    /// </summary>
    /// <param name="state">Stopped, playing, or paused.</param>
    /// <param name="title">The current row title, or empty when nothing is current.</param>
    /// <param name="positionMs">The playhead in milliseconds.</param>
    /// <param name="durationMs">The item length in milliseconds.</param>
    /// <param name="volume">The transport volume from 0 to 100.</param>
    /// <param name="shuffle">True when the session plays in shuffle order.</param>
    /// <returns>A snapshot that omits the lists.</returns>
    public static RemoteSnapshot Playhead(
        RemotePlaybackState state,
        string title,
        long positionMs,
        long durationMs,
        int volume,
        bool shuffle) =>
        new(state, title, positionMs, durationMs, volume, shuffle, [], includeRows: false, includeLibrary: false);

    /// <summary>
    /// Fills omitted lists from <paramref name="previous"/> so a new phone still receives the full picture.
    /// </summary>
    /// <param name="previous">The last stored snapshot, or null when none has been stored.</param>
    /// <returns>A snapshot that includes every list.</returns>
    public RemoteSnapshot Merge(RemoteSnapshot? previous)
    {
        if (IncludeRows && IncludeLibrary)
            return this;

        var rows = IncludeRows ? Rows : previous?.Rows ?? [];
        var tabs = IncludeLibrary ? Tabs : previous?.Tabs ?? [];
        var playlists = IncludeRows ? Playlists : previous?.Playlists ?? [];
        return new RemoteSnapshot(State, Title, PositionMs, DurationMs, Volume, Shuffle, rows, tabs, playlists);
    }

    /// <summary>
    /// Writes this snapshot as one JSON object. The object has no artist and no album.
    /// </summary>
    /// <returns>The JSON text.</returns>
    public string ToJson()
    {
        // PublishTrimmed disables reflection serialization, so write the snapshot with Utf8JsonWriter.
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("state", StateText(State));
            writer.WriteString("title", Title);
            writer.WriteNumber("positionMs", PositionMs);
            writer.WriteNumber("durationMs", DurationMs);
            writer.WriteNumber("volume", Volume);
            writer.WriteBoolean("shuffle", Shuffle);

            if (IncludeRows)
            {
                writer.WriteStartArray("rows");
                for (var i = 0; i < Rows.Count; i++)
                {
                    var row = Rows[i];
                    writer.WriteStartObject();
                    writer.WriteNumber("index", row.Index);
                    writer.WriteString("title", row.Title);
                    writer.WriteString("durationText", row.DurationText);
                    writer.WriteBoolean("current", row.Current);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();

                writer.WriteStartArray("playlists");
                for (var i = 0; i < Playlists.Count; i++)
                    writer.WriteStringValue(Playlists[i]);
                writer.WriteEndArray();
            }

            if (IncludeLibrary)
            {
                writer.WriteStartArray("tabs");
                for (var i = 0; i < Tabs.Count; i++)
                {
                    var tab = Tabs[i];
                    writer.WriteStartObject();
                    writer.WriteString("id", tab.Id);
                    writer.WriteString("title", tab.Title);
                    writer.WriteStartArray("files");
                    for (var f = 0; f < tab.Files.Count; f++)
                    {
                        var file = tab.Files[f];
                        writer.WriteStartObject();
                        writer.WriteNumber("index", file.Index);
                        writer.WriteString("title", file.Title);
                        writer.WriteString("durationText", file.DurationText);
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string StateText(RemotePlaybackState state) => state switch
    {
        RemotePlaybackState.Playing => "playing",
        RemotePlaybackState.Paused => "paused",
        _ => "stopped"
    };
}
