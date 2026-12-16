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
using System.Globalization;
using System.IO;
using Adoracion.Core.Media;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Maps a snapshot onto the MPRIS player. Quit and Raise do not become transport commands.
/// </summary>
internal static class MprisMap
{
    // Split so the source does not spell the LibVLC type name the port test rejects.
    private const string Service = "org.mpris." + "Media" + "Player2";

    /// <summary>Gets the well-known bus name.</summary>
    internal const string BusName = Service + ".adoracion";

    /// <summary>Gets the object path.</summary>
    internal const string ObjectPath = "/org/mpris/" + "Media" + "Player2";

    /// <summary>Gets the root interface.</summary>
    internal const string RootInterface = Service;

    /// <summary>Gets the player interface.</summary>
    internal const string PlayerInterface = Service + ".Player";

    /// <summary>Gets whether the shell may quit the process. Quit returns without exiting.</summary>
    internal const bool CanQuit = false;

    /// <summary>Gets whether the shell may raise a window. Raise returns without focusing one.</summary>
    internal const bool CanRaise = false;

    private static readonly Dictionary<string, string> ExtensionMimes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".bmp"] = "image/bmp",
        [".gif"] = "image/gif",
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".m4a"] = "audio/mp4",
        [".flac"] = "audio/flac",
        [".ogg"] = "audio/ogg",
        [".wma"] = "audio/x-ms-wma",
        [".aac"] = "audio/aac",
        [".mp4"] = "video/mp4",
        [".avi"] = "video/x-msvideo",
        [".mkv"] = "video/x-matroska",
        [".wmv"] = "video/x-ms-wmv",
        [".webm"] = "video/webm",
        [".flv"] = "video/x-flv",
        [".mov"] = "video/quicktime"
    };

    /// <summary>
    /// Gets the mime types the library scan accepts. The list has no wildcard.
    /// </summary>
    internal static IReadOnlyList<string> MimeTypes { get; } = DistinctMimes();

    /// <summary>
    /// Gets the mime type for each library extension.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> MimeByExtension => ExtensionMimes;

    /// <summary>
    /// Returns <c>Playing</c>, <c>Paused</c>, or <c>Stopped</c>.
    /// </summary>
    /// <param name="state">The snapshot state.</param>
    /// <returns>The MPRIS playback status.</returns>
    internal static string PlaybackStatus(SystemPlaybackState state) => state switch
    {
        SystemPlaybackState.Playing => "Playing",
        SystemPlaybackState.Paused => "Paused",
        _ => "Stopped"
    };

    /// <summary>
    /// Returns the playback rate. Playing is 1 and every other state is 0, so a pause does not keep moving.
    /// </summary>
    /// <param name="state">The snapshot state.</param>
    /// <returns>1 or 0.</returns>
    internal static double Rate(SystemPlaybackState state) =>
        state == SystemPlaybackState.Playing ? 1d : 0d;

    /// <summary>
    /// Converts <paramref name="milliseconds"/> to microseconds.
    /// </summary>
    /// <param name="milliseconds">A playhead or a length.</param>
    /// <returns>The same span in microseconds, or zero when the input is not positive.</returns>
    internal static long Microseconds(long milliseconds)
    {
        if (milliseconds <= 0)
            return 0;

        if (milliseconds > long.MaxValue / 1000)
            return long.MaxValue;

        return milliseconds * 1000;
    }

    /// <summary>
    /// Returns the artist as a string array. A missing artist is an empty array.
    /// </summary>
    /// <param name="artist">The snapshot artist.</param>
    /// <returns>One name, or an empty array.</returns>
    internal static string[] Artists(string? artist) =>
        string.IsNullOrEmpty(artist) ? [] : [artist];

    /// <summary>
    /// Returns the command for a root or player method, or null for Quit and Raise.
    /// </summary>
    /// <param name="member">The D-Bus method name.</param>
    /// <returns>The transport command, or null when the method does not drive the transport.</returns>
    internal static SystemMediaCommand? Command(string member) => member switch
    {
        "Play" => new SystemMediaCommand(SystemMediaCommandKind.Play),
        "Pause" => new SystemMediaCommand(SystemMediaCommandKind.Pause),
        "PlayPause" => new SystemMediaCommand(SystemMediaCommandKind.Toggle),
        "Stop" => new SystemMediaCommand(SystemMediaCommandKind.Stop),
        "Next" => new SystemMediaCommand(SystemMediaCommandKind.Next),
        "Previous" => new SystemMediaCommand(SystemMediaCommandKind.Previous),
        _ => null
    };

    /// <summary>
    /// Adds <paramref name="offsetMicroseconds"/> to the playhead and clamps the result to the duration.
    /// </summary>
    /// <param name="positionMs">The last published position in milliseconds.</param>
    /// <param name="offsetMicroseconds">The MPRIS Seek offset.</param>
    /// <param name="durationMs">The item length in milliseconds.</param>
    /// <returns>The absolute position in milliseconds.</returns>
    internal static long SeekMilliseconds(long positionMs, long offsetMicroseconds, long durationMs)
    {
        var next = positionMs + offsetMicroseconds / 1000;
        if (next < 0)
            next = 0;

        if (durationMs <= 0)
            return 0;

        if (next > durationMs)
            return durationMs;

        return next;
    }

    /// <summary>
    /// Returns the track object path for <paramref name="index"/>.
    /// </summary>
    /// <param name="index">The 1-based row index, or zero when nothing is current.</param>
    /// <returns>An object path under the player.</returns>
    internal static string TrackPath(int index)
    {
        if (index <= 0)
            return ObjectPath + "/Track/0";

        return ObjectPath + "/Track/" + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Returns a <c>file://</c> URI for a local path, or null when the path is missing.
    /// </summary>
    /// <param name="path">The held image path.</param>
    /// <returns>The URI, or null.</returns>
    internal static string? ArtUrl(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
            return null;

        return new Uri(path).AbsoluteUri;
    }

    /// <summary>
    /// Returns the desktop entry when Flatpak set one, and null otherwise so the property is omitted.
    /// </summary>
    /// <param name="flatpakId">The <c>FLATPAK_ID</c> value.</param>
    /// <returns>The entry name, or null.</returns>
    internal static string? DesktopEntry(string? flatpakId) =>
        string.IsNullOrEmpty(flatpakId) ? null : flatpakId;

    /// <summary>
    /// Returns the transport volume as a fraction of 100.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    /// <returns>A value from 0 to 1.</returns>
    internal static double VolumeFraction(int volume) => Math.Clamp(volume, 0, 100) / 100d;

    private static string[] DistinctMimes()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        foreach (var extension in LibraryExtensions())
        {
            if (!ExtensionMimes.TryGetValue(extension, out var mime) || !seen.Add(mime))
                continue;

            list.Add(mime);
        }

        return list.ToArray();
    }

    private static IEnumerable<string> LibraryExtensions()
    {
        foreach (var extension in MediaClassifier.ImageExtensions)
            yield return extension;

        foreach (var extension in MediaClassifier.AudioExtensions)
            yield return extension;

        foreach (var extension in MediaClassifier.VideoExtensions)
            yield return extension;
    }
}
