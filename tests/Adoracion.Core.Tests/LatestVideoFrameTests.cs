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
    /// Two frames offered before the paint runs leave only the second frame.
    /// </summary>
    [Fact]
    public void A_waiting_paint_keeps_only_the_newest_frame()
    {
        var mailbox = new LatestVideoFrame();
        Action? queued = null;
        VideoFrame? painted = null;
        var first = new VideoFrame(2, 2, 8, new byte[16]);
        var second = new VideoFrame(4, 4, 16, new byte[64]);

        mailbox.Offer(first, work => queued = work, frame => painted = frame);
        mailbox.Offer(second, work => queued = work, frame => painted = frame);

        Assert.Null(painted);
        Assert.NotNull(queued);
        queued!();
        Assert.Same(second, painted);
    }
}
