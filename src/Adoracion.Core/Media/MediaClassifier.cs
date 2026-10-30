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

namespace Adoracion.Core.Media;

/// <summary>
/// Classifies a path from its extension alone.
/// </summary>
public static class MediaClassifier
{
    private static readonly Dictionary<string, MediaType> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = MediaType.Image,
        [".jpeg"] = MediaType.Image,
        [".png"] = MediaType.Image,
        [".bmp"] = MediaType.Image,
        [".gif"] = MediaType.Image,
        [".mp3"] = MediaType.Audio,
        [".wav"] = MediaType.Audio,
        [".m4a"] = MediaType.Audio,
        [".flac"] = MediaType.Audio,
        [".ogg"] = MediaType.Audio,
        [".wma"] = MediaType.Audio,
        [".aac"] = MediaType.Audio,
        [".mp4"] = MediaType.Video,
        [".avi"] = MediaType.Video,
        [".mkv"] = MediaType.Video,
        [".wmv"] = MediaType.Video,
        [".webm"] = MediaType.Video,
        [".flv"] = MediaType.Video,
        [".mov"] = MediaType.Video
    };

    /// <summary>
    /// Gets the image extensions the library accepts.
    /// </summary>
    public static IReadOnlyList<string> ImageExtensions { get; } = [".jpg", ".jpeg", ".png", ".bmp", ".gif"];

    /// <summary>
    /// Gets the audio extensions the library accepts.
    /// </summary>
    public static IReadOnlyList<string> AudioExtensions { get; } = [".mp3", ".wav", ".m4a", ".flac", ".ogg", ".wma", ".aac"];

    /// <summary>
    /// Gets the video extensions the library accepts.
    /// </summary>
    public static IReadOnlyList<string> VideoExtensions { get; } = [".mp4", ".avi", ".mkv", ".wmv", ".webm", ".flv", ".mov"];

    /// <summary>
    /// Returns the media type for <paramref name="path"/>.
    /// </summary>
    /// <param name="path">A file path or file name. Only the extension is read.</param>
    /// <returns><see cref="MediaType.Unknown"/> when the extension is missing or not recognized.</returns>
    public static MediaType DetermineMediaType(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return MediaType.Unknown;

        var extension = Path.GetExtension(path);
        if (extension.Length == 0)
            return MediaType.Unknown;

        return Types.TryGetValue(extension, out var type) ? type : MediaType.Unknown;
    }

    /// <summary>
    /// Returns whether <paramref name="path"/> is an image.
    /// </summary>
    /// <param name="path">A file path or file name.</param>
    /// <returns>True when <see cref="DetermineMediaType"/> returns <see cref="MediaType.Image"/>.</returns>
    public static bool IsImageFile(string? path) => DetermineMediaType(path) == MediaType.Image;

    /// <summary>
    /// Returns whether <paramref name="path"/> is audio.
    /// </summary>
    /// <param name="path">A file path or file name.</param>
    /// <returns>True when <see cref="DetermineMediaType"/> returns <see cref="MediaType.Audio"/>.</returns>
    public static bool IsAudioFile(string? path) => DetermineMediaType(path) == MediaType.Audio;

    /// <summary>
    /// Returns whether <paramref name="path"/> is video.
    /// </summary>
    /// <param name="path">A file path or file name.</param>
    /// <returns>True when <see cref="DetermineMediaType"/> returns <see cref="MediaType.Video"/>.</returns>
    public static bool IsVideoFile(string? path) => DetermineMediaType(path) == MediaType.Video;
}
