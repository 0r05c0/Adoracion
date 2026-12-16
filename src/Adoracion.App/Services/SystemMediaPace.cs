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
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Decides when a playhead update is worth publishing. The shell interpolates while playback is running.
/// </summary>
public sealed class SystemMediaPace
{
    private SystemMediaSnapshot? _last;
    private long _lastAt;

    /// <summary>
    /// Returns whether <paramref name="snapshot"/> should be published at <paramref name="nowMs"/>.
    /// A track or state change publishes immediately. A playing position waits until a second has passed.
    /// </summary>
    /// <param name="snapshot">The snapshot the transport would publish.</param>
    /// <param name="nowMs">The clock in milliseconds. Tests pass this.</param>
    /// <returns>True when the session should receive <paramref name="snapshot"/>.</returns>
    public bool Accepts(SystemMediaSnapshot snapshot, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (_last is null || Differs(_last, snapshot))
        {
            Remember(snapshot, nowMs);
            return true;
        }

        if (snapshot.PositionMs == _last.PositionMs)
            return false;

        // A paused or stopped playhead is not interpolated, so it publishes immediately.
        if (snapshot.State == SystemPlaybackState.Playing && nowMs - _lastAt < 1000)
            return false;

        Remember(snapshot, nowMs);
        return true;
    }

    private void Remember(SystemMediaSnapshot snapshot, long nowMs)
    {
        _last = snapshot;
        _lastAt = nowMs;
    }

    private static bool Differs(SystemMediaSnapshot left, SystemMediaSnapshot right) =>
        left.State != right.State
        || left.Title != right.Title
        || left.TrackIndex != right.TrackIndex
        || left.DurationMs != right.DurationMs
        || left.ArtPath != right.ArtPath
        || left.Artist != right.Artist
        || left.Album != right.Album
        || left.Volume != right.Volume
        || left.CanPlay != right.CanPlay
        || left.CanPause != right.CanPause
        || left.CanStop != right.CanStop
        || left.CanGoNext != right.CanGoNext
        || left.CanGoPrevious != right.CanGoPrevious
        || left.CanSeek != right.CanSeek;
}
