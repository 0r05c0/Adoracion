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
/// Checks the fields a library or playlist row needs.
/// </summary>
public class MediaFileTests
{
    /// <summary>
    /// A file can carry its path, name, duration text, and playback flags.
    /// </summary>
    [Fact]
    public void Represents_path_name_duration_and_flags()
    {
        var file = new MediaFile
        {
            FilePath = @"C:\Music\hymn.mp3",
            Name = "hymn.mp3",
            Duration = "03:12",
            IsFavorite = true,
            IsMissing = true,
            IsNowPlaying = true,
            Type = MediaType.Audio
        };

        Assert.Equal(@"C:\Music\hymn.mp3", file.FilePath);
        Assert.Equal("hymn.mp3", file.Name);
        Assert.Equal("03:12", file.Duration);
        Assert.True(file.IsFavorite);
        Assert.True(file.IsMissing);
        Assert.True(file.IsNowPlaying);
        Assert.Equal(MediaType.Audio, file.Type);
    }
}
