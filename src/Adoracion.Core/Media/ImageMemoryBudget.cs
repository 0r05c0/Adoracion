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

namespace Adoracion.Core.Media;

/// <summary>
/// Chooses how wide a still image is decoded, and how many decoded copies stay in memory.
/// A machine under 5 GB keeps a 1920-wide copy and two entries. A larger machine keeps the screen width and four entries.
/// </summary>
public static class ImageMemoryBudget
{
    /// <summary>
    /// Gets the widest decode used on a machine under <see cref="LowRamThresholdBytes"/>.
    /// </summary>
    public const int LowRamWidth = 1920;

    /// <summary>
    /// Gets the decode width used for a preview whose control has not been measured yet.
    /// </summary>
    public const int PreviewFallbackWidth = 480;

    /// <summary>
    /// Gets the memory limit. A 4 GB PC is under it. An 8 GB PC is not.
    /// </summary>
    public const long LowRamThresholdBytes = 5L * 1024 * 1024 * 1024;

    /// <summary>
    /// Reads the memory the runtime can use. The check matches a 4 GB PC and leaves an 8 GB PC uncapped.
    /// </summary>
    /// <returns>The available bytes reported by the runtime.</returns>
    public static long AvailableBytes() => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;

    /// <summary>
    /// Returns whether <paramref name="availableBytes"/> is under the 5 GB line.
    /// </summary>
    /// <param name="availableBytes">The bytes <see cref="AvailableBytes"/> would report.</param>
    /// <returns>True under 5 GB.</returns>
    public static bool IsLowRam(long availableBytes) => availableBytes < LowRamThresholdBytes;

    /// <summary>
    /// Returns the pixel width to decode. An unknown width uses 1920. Low RAM never goes past 1920.
    /// </summary>
    /// <param name="requestedWidth">The screen or preview width. Zero means the size is not known yet.</param>
    /// <param name="availableBytes">The bytes available to the process.</param>
    /// <returns>The decode width.</returns>
    public static int DecodeWidth(int requestedWidth, long availableBytes)
    {
        var width = requestedWidth > 0 ? requestedWidth : LowRamWidth;
        if (IsLowRam(availableBytes) && width > LowRamWidth)
            width = LowRamWidth;

        return width;
    }

    /// <summary>
    /// Returns how many decoded stills stay cached.
    /// </summary>
    /// <param name="availableBytes">The bytes available to the process.</param>
    /// <returns>Two on low RAM, otherwise four.</returns>
    public static int CacheLimit(long availableBytes) => IsLowRam(availableBytes) ? 2 : 4;
}
