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

namespace Adoracion.Core.Shell;

/// <summary>
/// Playback state published to the system media session.
/// </summary>
public enum SystemPlaybackState
{
    /// <summary>Gets the stopped state. A held image uses this too.</summary>
    Stopped,

    /// <summary>Gets the playing state.</summary>
    Playing,

    /// <summary>Gets the paused state. Stop clears the row, so a stopped transport is not paused.</summary>
    Paused
}

/// <summary>
/// A command from the system media session.
/// </summary>
public enum SystemMediaCommandKind
{
    /// <summary>Gets play. The transport runs it only when playback is not running.</summary>
    Play,

    /// <summary>Gets pause. The transport runs it only when playback is running.</summary>
    Pause,

    /// <summary>Gets play/pause.</summary>
    Toggle,

    /// <summary>Gets stop.</summary>
    Stop,

    /// <summary>Gets next.</summary>
    Next,

    /// <summary>Gets previous.</summary>
    Previous,

    /// <summary>Gets an absolute seek. <see cref="SystemMediaCommand.PositionMs"/> is the position.</summary>
    Seek
}

/// <summary>
/// One command reported by <see cref="ISystemMediaService"/>.
/// </summary>
public sealed class SystemMediaCommand
{
    /// <summary>
    /// Creates a command. Seek uses <paramref name="positionMs"/> as the absolute position.
    /// </summary>
    /// <param name="kind">Which command the shell sent.</param>
    /// <param name="positionMs">The absolute position in milliseconds. Other commands leave this at zero.</param>
    public SystemMediaCommand(SystemMediaCommandKind kind, long positionMs = 0)
    {
        Kind = kind;
        PositionMs = positionMs;
    }

    /// <summary>Gets which command the shell sent.</summary>
    public SystemMediaCommandKind Kind { get; }

    /// <summary>Gets the absolute seek position in milliseconds.</summary>
    public long PositionMs { get; }
}

/// <summary>
/// The now-playing card and which shell controls are enabled.
/// The port has no window handle, WinRT type, D-Bus type, or Avalonia type.
/// </summary>
public sealed class SystemMediaSnapshot
{
    /// <summary>
    /// Creates a snapshot. Artist and album stay empty when the library row has no such fields.
    /// </summary>
    /// <param name="state">Stopped, playing, or paused.</param>
    /// <param name="title">The current row title, or empty when nothing is current.</param>
    /// <param name="positionMs">The playhead in milliseconds.</param>
    /// <param name="durationMs">The item length in milliseconds.</param>
    /// <param name="canPlay">True when the shell may send play.</param>
    /// <param name="canPause">True when the shell may send pause.</param>
    /// <param name="canStop">True when the shell may send stop.</param>
    /// <param name="canGoNext">True when the shell may send next.</param>
    /// <param name="canGoPrevious">True when the shell may send previous.</param>
    /// <param name="canSeek">True when the shell may seek.</param>
    /// <param name="artist">The artist, when the row has one.</param>
    /// <param name="album">The album, when the row has one.</param>
    /// <param name="artPath">A local image path for a held still. Audio and video leave this empty.</param>
    /// <param name="trackIndex">The 1-based playlist index, or zero when no row is current.</param>
    /// <param name="volume">The transport volume from 0 to 100.</param>
    public SystemMediaSnapshot(
        SystemPlaybackState state,
        string title,
        long positionMs,
        long durationMs,
        bool canPlay,
        bool canPause,
        bool canStop,
        bool canGoNext,
        bool canGoPrevious,
        bool canSeek,
        string? artist = null,
        string? album = null,
        string? artPath = null,
        int trackIndex = 0,
        int volume = 0)
    {
        State = state;
        Title = title ?? string.Empty;
        PositionMs = positionMs;
        DurationMs = durationMs;
        CanPlay = canPlay;
        CanPause = canPause;
        CanStop = canStop;
        CanGoNext = canGoNext;
        CanGoPrevious = canGoPrevious;
        CanSeek = canSeek;
        Artist = string.IsNullOrEmpty(artist) ? null : artist;
        Album = string.IsNullOrEmpty(album) ? null : album;
        ArtPath = string.IsNullOrEmpty(artPath) ? null : artPath;
        TrackIndex = trackIndex;
        Volume = volume;
    }

    /// <summary>Gets the playback state.</summary>
    public SystemPlaybackState State { get; }

    /// <summary>Gets the current row title.</summary>
    public string Title { get; }

    /// <summary>Gets the playhead in milliseconds.</summary>
    public long PositionMs { get; }

    /// <summary>Gets the item length in milliseconds.</summary>
    public long DurationMs { get; }

    /// <summary>Gets whether the shell may send play.</summary>
    public bool CanPlay { get; }

    /// <summary>Gets whether the shell may send pause.</summary>
    public bool CanPause { get; }

    /// <summary>Gets whether the shell may send stop.</summary>
    public bool CanStop { get; }

    /// <summary>Gets whether the shell may send next.</summary>
    public bool CanGoNext { get; }

    /// <summary>Gets whether the shell may send previous.</summary>
    public bool CanGoPrevious { get; }

    /// <summary>Gets whether the shell may seek.</summary>
    public bool CanSeek { get; }

    /// <summary>Gets the artist, or null when the row has none.</summary>
    public string? Artist { get; }

    /// <summary>Gets the album, or null when the row has none.</summary>
    public string? Album { get; }

    /// <summary>Gets the held image path, or null for audio, video, and an idle session.</summary>
    public string? ArtPath { get; }

    /// <summary>Gets the 1-based playlist index, or zero when no row is current.</summary>
    public int TrackIndex { get; }

    /// <summary>Gets the transport volume from 0 to 100.</summary>
    public int Volume { get; }
}
