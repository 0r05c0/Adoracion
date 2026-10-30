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
/// Checks duration text without starting an engine.
/// </summary>
public class DurationReaderTests
{
    /// <summary>
    /// A known duration is formatted with the transport clock.
    /// </summary>
    [Fact]
    public async Task Known_duration_is_formatted()
    {
        var path = Path.GetTempFileName();
        try
        {
            var file = new MediaFile { FilePath = path, Name = "hymn", Type = MediaType.Audio };
            var reader = new DurationReader(new FakeProbe(61_000));

            await reader.ReadAsync(file);

            Assert.Equal("01:01", file.Duration);
            Assert.False(file.IsMissing);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A probe failure stays inside the reader.
    /// </summary>
    [Fact]
    public async Task Failure_does_not_throw()
    {
        var path = Path.GetTempFileName();
        try
        {
            var file = new MediaFile { FilePath = path, Type = MediaType.Video };
            var reader = new DurationReader(new FakeProbe(null, fail: true));

            await reader.ReadAsync(file);

            Assert.Null(file.Duration);
            Assert.False(file.IsMissing);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Images are not probed. A missing file is flagged.
    /// </summary>
    [Fact]
    public async Task Image_is_skipped_and_a_missing_file_is_flagged()
    {
        var probe = new FakeProbe(5_000);
        var reader = new DurationReader(probe);
        var image = new MediaFile { FilePath = "cover.jpg", Type = MediaType.Image, Duration = "keep" };

        await reader.ReadAsync(image);
        var missing = new MediaFile { FilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mp3"), Type = MediaType.Audio };
        await reader.ReadAsync(missing);

        Assert.Equal("keep", image.Duration);
        Assert.Equal(0, probe.Calls);
        Assert.True(missing.IsMissing);
    }

    private sealed class FakeProbe : IDurationProbe
    {
        private readonly long? _duration;
        private readonly bool _fail;

        public FakeProbe(long? duration, bool fail = false)
        {
            _duration = duration;
            _fail = fail;
        }

        public int Calls { get; private set; }

        public Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (_fail)
                throw new InvalidOperationException("probe failed");

            return Task.FromResult(_duration);
        }
    }
}
