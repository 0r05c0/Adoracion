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

    /// <summary>
    /// A duration probe opens one engine and keeps it. The next play follows a saved change, in both directions.
    /// </summary>
#if LINUX
    [Fact]
#else
    [Fact(Skip = "The native engine runs here on Linux.")]
#endif
    public async Task The_next_play_follows_the_saved_engine()
    {
        if (!new InstalledEngineAvailability(AppContext.BaseDirectory).IsLibVlcAvailable)
            return;

        var clip = Path.Combine(AppContext.BaseDirectory, "media", "sample.mp4");
        var settings = new MemorySettings();
        var availability = new PresentLibVlc();
        using var playback = new EnginePlayback(new Lazy<ISettingsStore>(settings), availability, new NoLog());

        await playback.TryGetDurationAsync(clip);
        Assert.Equal(MediaEngineKind.Native, playback.ActiveKind);

        settings.SetSetting(SettingKeys.MediaEngine, EngineChoice.LibVlcSetting);
        await playback.TryGetDurationAsync(clip);
        Assert.Equal(MediaEngineKind.Native, playback.ActiveKind);

        var frame = await PlayFrame(playback, clip);
        Assert.Equal(MediaEngineKind.LibVlc, playback.ActiveKind);
        Assert.Equal(64, frame.Width);
        Assert.Equal(64, frame.Height);
        playback.Stop();

        settings.SetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting);
        frame = await PlayFrame(playback, clip);
        Assert.Equal(MediaEngineKind.Native, playback.ActiveKind);
        Assert.Equal(64, frame.Width);
        Assert.Equal(64, frame.Height);
        playback.Stop();
    }

    private static async Task<VideoFrame> PlayFrame(EnginePlayback playback, string clip)
    {
        VideoFrame? frame = null;
        void OnFrame(object? sender, VideoFrame delivered) => frame ??= delivered;
        playback.FrameReady += OnFrame;
        try
        {
            await playback.PlayAsync(clip);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (frame is null && watch.Elapsed < TimeSpan.FromSeconds(15))
                Thread.Sleep(20);
        }
        finally
        {
            playback.FrameReady -= OnFrame;
        }

        Assert.NotNull(frame);
        return frame;
    }

    private sealed class PresentLibVlc : IEngineAvailability
    {
        public bool IsLibVlcAvailable => true;
    }

    private sealed class MemorySettings : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new();

        public event EventHandler<SettingChangedEventArgs>? SettingChanged
        {
            add { }
            remove { }
        }

        public string GetSetting(string key, string defaultValue = "") =>
            _values.TryGetValue(key, out var value) ? value : defaultValue;

        public void SetSetting(string key, string value) => _values[key] = value;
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
