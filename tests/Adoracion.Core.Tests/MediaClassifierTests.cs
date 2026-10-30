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

using Adoracion.Core.Media;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks extension classification.
/// </summary>
public class MediaClassifierTests
{
    /// <summary>
    /// Each known extension maps to one media type.
    /// </summary>
    [Theory]
    [InlineData("hymn.jpg", MediaType.Image)]
    [InlineData("hymn.jpeg", MediaType.Image)]
    [InlineData("hymn.png", MediaType.Image)]
    [InlineData("hymn.bmp", MediaType.Image)]
    [InlineData("hymn.gif", MediaType.Image)]
    [InlineData("hymn.mp3", MediaType.Audio)]
    [InlineData("hymn.wav", MediaType.Audio)]
    [InlineData("hymn.m4a", MediaType.Audio)]
    [InlineData("hymn.flac", MediaType.Audio)]
    [InlineData("hymn.ogg", MediaType.Audio)]
    [InlineData("hymn.wma", MediaType.Audio)]
    [InlineData("hymn.aac", MediaType.Audio)]
    [InlineData("hymn.mp4", MediaType.Video)]
    [InlineData("hymn.avi", MediaType.Video)]
    [InlineData("hymn.mkv", MediaType.Video)]
    [InlineData("hymn.wmv", MediaType.Video)]
    [InlineData("hymn.webm", MediaType.Video)]
    [InlineData("hymn.flv", MediaType.Video)]
    [InlineData("hymn.mov", MediaType.Video)]
    [InlineData(null, MediaType.Unknown)]
    [InlineData("", MediaType.Unknown)]
    [InlineData("hymn", MediaType.Unknown)]
    [InlineData("hymn.txt", MediaType.Unknown)]
    public void Classifies_each_extension(string? path, MediaType expected)
    {
        Assert.Equal(expected, MediaClassifier.DetermineMediaType(path));
    }

    /// <summary>
    /// Upper-case extensions classify the same way as lower-case ones.
    /// </summary>
    [Fact]
    public void Classification_ignores_extension_case_and_directory()
    {
        Assert.Equal(MediaType.Audio, MediaClassifier.DetermineMediaType(@"C:\Music\Hymn.MP3"));
    }

    /// <summary>
    /// The image, audio, and video helpers agree with <see cref="MediaClassifier.DetermineMediaType"/>.
    /// </summary>
    [Theory]
    [InlineData("slide.png", true, false, false)]
    [InlineData("song.flac", false, true, false)]
    [InlineData("clip.mov", false, false, true)]
    [InlineData("notes.txt", false, false, false)]
    [InlineData(null, false, false, false)]
    public void Helpers_match_determine_media_type(string? path, bool image, bool audio, bool video)
    {
        var type = MediaClassifier.DetermineMediaType(path);

        Assert.Equal(image, MediaClassifier.IsImageFile(path));
        Assert.Equal(audio, MediaClassifier.IsAudioFile(path));
        Assert.Equal(video, MediaClassifier.IsVideoFile(path));
        Assert.Equal(type == MediaType.Image, MediaClassifier.IsImageFile(path));
        Assert.Equal(type == MediaType.Audio, MediaClassifier.IsAudioFile(path));
        Assert.Equal(type == MediaType.Video, MediaClassifier.IsVideoFile(path));
    }
}
