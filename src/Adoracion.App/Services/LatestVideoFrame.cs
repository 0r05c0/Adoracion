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
using System.Threading;
using Adoracion.Core.Media;

namespace Adoracion.App.Services;

/// <summary>
/// Keeps the newest video frame and drops any frame that arrives before the UI paints it.
/// </summary>
internal sealed class LatestVideoFrame
{
    private VideoFrame? _latest;
    private int _posted;

    /// <summary>
    /// Remembers <paramref name="frame"/> and posts one paint. A frame that arrives while a paint is queued replaces the waiting frame.
    /// </summary>
    /// <param name="frame">The frame the engine just delivered.</param>
    /// <param name="post">Queues the paint on the operator thread.</param>
    /// <param name="present">Paints the newest frame.</param>
    public void Offer(VideoFrame frame, Action<Action> post, Action<VideoFrame> present)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(present);
        Volatile.Write(ref _latest, frame);
        if (Interlocked.Exchange(ref _posted, 1) == 1)
            return;

        post(() => Drain(post, present));
    }

    private void Drain(Action<Action> post, Action<VideoFrame> present)
    {
        var frame = Interlocked.Exchange(ref _latest, null);
        Volatile.Write(ref _posted, 0);
        if (frame is not null)
            present(frame);

        // A frame that arrived during the paint is still waiting. Queue one more drain.
        if (Volatile.Read(ref _latest) is not null && Interlocked.Exchange(ref _posted, 1) == 0)
            post(() => Drain(post, present));
    }
}
