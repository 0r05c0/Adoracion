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

using Adoracion.App.Services;
using Adoracion.Core.Media;

namespace Adoracion.Core.Tests;

/// <summary>
/// A late video frame replaces the one still waiting to be painted.
/// </summary>
public class LatestVideoFrameTests
{
    /// <summary>
    /// Three frames offered before the paint leave only the last frame, and both surfaces receive it.
    /// </summary>
    [Fact]
    public void Three_frames_before_paint_present_only_the_last_one()
    {
        var mailbox = new LatestVideoFrame();
        Action? queued = null;
        VideoFrame? audience = null;
        VideoFrame? preview = null;
        var first = Frame(2);
        var second = Frame(4);
        var third = Frame(6);

        void Offer(VideoFrame frame) =>
            mailbox.Offer(
                frame,
                work => queued = work,
                latest =>
                {
                    audience = latest;
                    preview = latest;
                });

        Offer(first);
        Offer(second);
        Offer(third);

        Assert.Null(audience);
        Assert.NotNull(queued);
        queued!();
        Assert.Same(third, audience);
        Assert.Same(third, preview);
    }

    /// <summary>
    /// A frame offered after a paint is presented on the next paint.
    /// </summary>
    [Fact]
    public void A_frame_offered_after_paint_is_presented_on_the_next_paint()
    {
        var mailbox = new LatestVideoFrame();
        Action? queued = null;
        VideoFrame? painted = null;
        var first = Frame(2);
        var second = Frame(4);

        mailbox.Offer(first, work => queued = work, frame => painted = frame);
        queued!();
        Assert.Same(first, painted);

        mailbox.Offer(second, work => queued = work, frame => painted = frame);
        Assert.Same(first, painted);
        queued!();
        Assert.Same(second, painted);
    }

    /// <summary>
    /// Cancel drops a waiting frame so a later paint does not show it.
    /// </summary>
    [Fact]
    public void Cancel_drops_a_pending_frame()
    {
        var mailbox = new LatestVideoFrame();
        Action? queued = null;
        VideoFrame? painted = null;

        mailbox.Offer(Frame(2), work => queued = work, frame => painted = frame);
        mailbox.Cancel();
        queued!();

        Assert.Null(painted);
    }

    private static VideoFrame Frame(int size) =>
        new(size, size, size * 4, new byte[size * size * 4]);
}
