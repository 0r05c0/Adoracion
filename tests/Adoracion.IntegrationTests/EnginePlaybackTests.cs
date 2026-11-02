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

using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Engines;
using Adoracion.Infrastructure.Settings;

namespace Adoracion.IntegrationTests;

/// <summary>
/// The engine selector tells the audience window what started and what stopped.
/// </summary>
public class EnginePlaybackTests
{
    /// <summary>
    /// Playing the sample clip raises the path, and stop raises null.
    /// </summary>
#if LINUX
    [Fact]
#else
    [Fact(Skip = "The native engine runs here on Linux.")]
#endif
    public async Task Play_and_stop_announce_the_now_playing_path()
    {
        var data = Path.Combine(Path.GetTempPath(), "adoracion-engine-" + Guid.NewGuid().ToString("N"));
        try
        {
            var settings = new SqliteSettingsStore(data);
            using var playback = new EnginePlayback(new Lazy<ISettingsStore>(settings), new NoLibVlc(), new NoLog());
            var seen = new List<string?>();
            playback.NowPlayingChanged += (_, path) => seen.Add(path);

            var clip = Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4");
            await playback.PlayAsync(clip);
            playback.Stop();

            Assert.Equal(new string?[] { clip, null }, seen);
        }
        finally
        {
            if (Directory.Exists(data))
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                Directory.Delete(data, recursive: true);
            }
        }
    }

    private sealed class NoLibVlc : IEngineAvailability
    {
        public bool IsLibVlcAvailable => false;
    }

    private sealed class NoLog : ILoggingService
    {
        public void Log(string message)
        {
        }
    }
}
