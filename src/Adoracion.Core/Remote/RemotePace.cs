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

namespace Adoracion.Core.Remote;

/// <summary>
/// Decides when a playhead update is worth sending to the phone.
/// A track, state, volume, shuffle, or row change is sent at once. A playing position waits one second.
/// </summary>
public sealed class RemotePace
{
    private RemoteSnapshot? _last;
    private long _lastAt;

    /// <summary>
    /// Returns whether <paramref name="snapshot"/> should be published at <paramref name="nowMs"/>.
    /// </summary>
    /// <param name="snapshot">The snapshot the transport would publish.</param>
    /// <param name="nowMs">The clock in milliseconds. Tests pass this.</param>
    /// <returns>True when the phone should receive <paramref name="snapshot"/>.</returns>
    public bool Accepts(RemoteSnapshot snapshot, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (_last is null || Differs(_last, snapshot))
        {
            Remember(snapshot, nowMs);
            return true;
        }

        if (snapshot.PositionMs == _last.PositionMs)
            return false;

        // A paused or stopped playhead is not moving on its own, so it is sent at once.
        if (snapshot.State == RemotePlaybackState.Playing && nowMs - _lastAt < 1000)
            return false;

        Remember(snapshot, nowMs);
        return true;
    }

    private void Remember(RemoteSnapshot snapshot, long nowMs)
    {
        _last = snapshot;
        _lastAt = nowMs;
    }

    private static bool Differs(RemoteSnapshot left, RemoteSnapshot right) =>
        left.State != right.State
        || left.Title != right.Title
        || left.DurationMs != right.DurationMs
        || left.Volume != right.Volume
        || left.Shuffle != right.Shuffle
        || (right.IncludeRows && RowsDiffer(left, right))
        || (right.IncludeLibrary && TabsDiffer(left, right))
        || (right.IncludeRows && PlaylistsDiffer(left, right));

    private static bool RowsDiffer(RemoteSnapshot left, RemoteSnapshot right)
    {
        if (left.Rows.Count != right.Rows.Count)
            return true;

        for (var i = 0; i < left.Rows.Count; i++)
        {
            var a = left.Rows[i];
            var b = right.Rows[i];
            if (a.Index != b.Index || a.Title != b.Title || a.DurationText != b.DurationText || a.Current != b.Current)
                return true;
        }

        return false;
    }

    private static bool TabsDiffer(RemoteSnapshot left, RemoteSnapshot right)
    {
        if (left.Tabs.Count != right.Tabs.Count)
            return true;

        for (var i = 0; i < left.Tabs.Count; i++)
        {
            var a = left.Tabs[i];
            var b = right.Tabs[i];
            if (a.Id != b.Id || a.Title != b.Title || a.Files.Count != b.Files.Count)
                return true;

            for (var f = 0; f < a.Files.Count; f++)
            {
                var fa = a.Files[f];
                var fb = b.Files[f];
                if (fa.Index != fb.Index || fa.Title != fb.Title || fa.DurationText != fb.DurationText)
                    return true;
            }
        }

        return false;
    }

    private static bool PlaylistsDiffer(RemoteSnapshot left, RemoteSnapshot right)
    {
        if (left.Playlists.Count != right.Playlists.Count)
            return true;

        for (var i = 0; i < left.Playlists.Count; i++)
        {
            if (!string.Equals(left.Playlists[i], right.Playlists[i], StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
