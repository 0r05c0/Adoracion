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
using System.Text.Json;

namespace Adoracion.Core.Remote;

/// <summary>
/// A command from the phone page.
/// </summary>
public enum RemoteCommandKind
{
    /// <summary>Gets play. The transport runs it only when playback is not running.</summary>
    Play,

    /// <summary>Gets pause. The transport runs it only when playback is running.</summary>
    Pause,

    /// <summary>Gets play/pause.</summary>
    Toggle,

    /// <summary>Gets stop. The phone page has no stop button. The command still exists.</summary>
    Stop,

    /// <summary>Gets next.</summary>
    Next,

    /// <summary>Gets previous.</summary>
    Previous,

    /// <summary>Gets an absolute seek. <see cref="RemoteCommand.PositionMs"/> is the position.</summary>
    Seek,

    /// <summary>Gets a volume change. <see cref="RemoteCommand.Volume"/> is from 0 to 100.</summary>
    SetVolume,

    /// <summary>Gets a request to start one row. <see cref="RemoteCommand.Index"/> is zero-based.</summary>
    PlayIndex,

    /// <summary>Gets a shuffle change. <see cref="RemoteCommand.Enabled"/> is the new flag.</summary>
    Shuffle,

    /// <summary>Gets a playlist reorder. <see cref="RemoteCommand.Index"/> is from, <see cref="RemoteCommand.ToIndex"/> is to.</summary>
    Move,

    /// <summary>Gets a request to play one library file. <see cref="RemoteCommand.TabId"/> and <see cref="RemoteCommand.Index"/> select it.</summary>
    PlayLibrary,

    /// <summary>Gets a request to enqueue one library file. <see cref="RemoteCommand.TabId"/> and <see cref="RemoteCommand.Index"/> select it.</summary>
    EnqueueLibrary,

    /// <summary>Gets a request to remove one playlist row. <see cref="RemoteCommand.Index"/> is zero-based.</summary>
    Remove,

    /// <summary>Gets a request to clear the playlist. Playing keeps the current row; stopped clears every row.</summary>
    Clear,

    /// <summary>Gets a request to replace the session with a saved playlist and play the first row. <see cref="RemoteCommand.Name"/> is the playlist name.</summary>
    PlayPlaylist,

    /// <summary>Gets a request to append a saved playlist. <see cref="RemoteCommand.Name"/> is the playlist name.</summary>
    EnqueuePlaylist
}

/// <summary>
/// One command reported by <see cref="IRemoteControlHost"/>.
/// </summary>
public sealed class RemoteCommand
{
    /// <summary>
    /// Creates a command.
    /// </summary>
    /// <param name="kind">Which command the phone sent.</param>
    /// <param name="positionMs">The absolute seek position in milliseconds.</param>
    /// <param name="volume">The volume from 0 to 100.</param>
    /// <param name="index">The zero-based row.</param>
    /// <param name="enabled">The shuffle flag.</param>
    /// <param name="toIndex">The destination row for <see cref="RemoteCommandKind.Move"/>.</param>
    /// <param name="tabId">The library tab for <see cref="RemoteCommandKind.PlayLibrary"/>.</param>
    /// <param name="name">The saved playlist name for <see cref="RemoteCommandKind.PlayPlaylist"/>.</param>
    public RemoteCommand(
        RemoteCommandKind kind,
        long positionMs = 0,
        int volume = 0,
        int index = 0,
        bool enabled = false,
        int toIndex = 0,
        string? tabId = null,
        string? name = null)
    {
        Kind = kind;
        PositionMs = positionMs;
        Volume = volume;
        Index = index;
        Enabled = enabled;
        ToIndex = toIndex;
        TabId = tabId ?? string.Empty;
        Name = name ?? string.Empty;
    }

    /// <summary>Gets which command the phone sent.</summary>
    public RemoteCommandKind Kind { get; }

    /// <summary>Gets the absolute seek position in milliseconds.</summary>
    public long PositionMs { get; }

    /// <summary>Gets the volume from 0 to 100.</summary>
    public int Volume { get; }

    /// <summary>Gets the zero-based row for <see cref="RemoteCommandKind.PlayIndex"/> and the source for <see cref="RemoteCommandKind.Move"/>.</summary>
    public int Index { get; }

    /// <summary>Gets the shuffle flag for <see cref="RemoteCommandKind.Shuffle"/>.</summary>
    public bool Enabled { get; }

    /// <summary>Gets the destination row for <see cref="RemoteCommandKind.Move"/>.</summary>
    public int ToIndex { get; }

    /// <summary>Gets the library tab id for <see cref="RemoteCommandKind.PlayLibrary"/>.</summary>
    public string TabId { get; }

    /// <summary>Gets the saved playlist name for <see cref="RemoteCommandKind.PlayPlaylist"/>.</summary>
    public string Name { get; }
}

/// <summary>
/// Reads one phone command from a JSON object. A body that is not that object, and an unknown command, produce nothing.
/// </summary>
public static class RemoteCommandReader
{
    /// <summary>
    /// Reads <paramref name="json"/>. Volume outside 0–100 is clamped. A negative or missing index produces nothing.
    /// </summary>
    /// <param name="json">The request body.</param>
    /// <returns>The command, or null when the body is not a known command.</returns>
    public static RemoteCommand? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("command", out var nameElement)
                || nameElement.ValueKind != JsonValueKind.String)
                return null;

            var name = nameElement.GetString();
            var body = document.RootElement;
            return name switch
            {
                "play" => new RemoteCommand(RemoteCommandKind.Play),
                "pause" => new RemoteCommand(RemoteCommandKind.Pause),
                "toggle" => new RemoteCommand(RemoteCommandKind.Toggle),
                "stop" => new RemoteCommand(RemoteCommandKind.Stop),
                "next" => new RemoteCommand(RemoteCommandKind.Next),
                "previous" => new RemoteCommand(RemoteCommandKind.Previous),
                "seek" => Seek(body),
                "setVolume" => Volume(body),
                "playIndex" => Index(body),
                "shuffle" => Shuffle(body),
                "move" => Move(body),
                "playLibrary" => PlayLibrary(body),
                "enqueueLibrary" => EnqueueLibrary(body),
                "remove" => Remove(body),
                "clear" => new RemoteCommand(RemoteCommandKind.Clear),
                "playPlaylist" => NamedPlaylist(body, RemoteCommandKind.PlayPlaylist),
                "enqueuePlaylist" => NamedPlaylist(body, RemoteCommandKind.EnqueuePlaylist),
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static RemoteCommand? Seek(JsonElement body)
    {
        if (!TryInt64(body, "positionMs", out var position))
            return null;

        if (position < 0)
            position = 0;

        return new RemoteCommand(RemoteCommandKind.Seek, positionMs: position);
    }

    private static RemoteCommand? Volume(JsonElement body)
    {
        if (!TryInt32(body, "volume", out var volume))
            return null;

        return new RemoteCommand(RemoteCommandKind.SetVolume, volume: Math.Clamp(volume, 0, 100));
    }

    private static RemoteCommand? Index(JsonElement body)
    {
        if (!TryInt32(body, "index", out var index) || index < 0)
            return null;

        return new RemoteCommand(RemoteCommandKind.PlayIndex, index: index);
    }

    private static RemoteCommand? Shuffle(JsonElement body)
    {
        if (!body.TryGetProperty("enabled", out var enabled) || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return null;

        return new RemoteCommand(RemoteCommandKind.Shuffle, enabled: enabled.GetBoolean());
    }

    private static RemoteCommand? Move(JsonElement body)
    {
        if (!TryInt32(body, "from", out var from) || from < 0)
            return null;

        if (!TryInt32(body, "to", out var to) || to < 0)
            return null;

        return new RemoteCommand(RemoteCommandKind.Move, index: from, toIndex: to);
    }

    private static RemoteCommand? Remove(JsonElement body)
    {
        if (!TryInt32(body, "index", out var index) || index < 0)
            return null;

        return new RemoteCommand(RemoteCommandKind.Remove, index: index);
    }

    private static RemoteCommand? PlayLibrary(JsonElement body) =>
        Library(body, RemoteCommandKind.PlayLibrary);

    private static RemoteCommand? EnqueueLibrary(JsonElement body) =>
        Library(body, RemoteCommandKind.EnqueueLibrary);

    private static RemoteCommand? NamedPlaylist(JsonElement body, RemoteCommandKind kind)
    {
        if (!body.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String)
            return null;

        var value = name.GetString();
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return new RemoteCommand(kind, name: value);
    }

    private static RemoteCommand? Library(JsonElement body, RemoteCommandKind kind)
    {
        if (!body.TryGetProperty("tab", out var tab) || tab.ValueKind != JsonValueKind.String)
            return null;

        var tabId = tab.GetString();
        if (string.IsNullOrWhiteSpace(tabId))
            return null;

        if (!TryInt32(body, "index", out var index) || index < 0)
            return null;

        return new RemoteCommand(kind, index: index, tabId: tabId);
    }

    private static bool TryInt32(JsonElement body, string name, out int value)
    {
        value = 0;
        if (!body.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Number)
            return false;

        return property.TryGetInt32(out value);
    }

    private static bool TryInt64(JsonElement body, string name, out long value)
    {
        value = 0;
        if (!body.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Number)
            return false;

        return property.TryGetInt64(out value);
    }
}
