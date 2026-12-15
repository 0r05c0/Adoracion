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

using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Adoracion.App.Controls;
using Adoracion.App.Media;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;

namespace Adoracion.UITests;

/// <summary>
/// Idle and playlist stills decode to a target width, and a 4 GB machine stays at 1920.
/// </summary>
public class StillImageTests
{
    /// <summary>
    /// A wide file decoded for a narrow target comes back at that target, not at the file size.
    /// </summary>
    [AvaloniaFact]
    public void A_wide_file_decodes_at_the_requested_width()
    {
        var path = WritePng(80, 20);
        var loader = new StillImageLoader(() => 8L * 1024 * 1024 * 1024);
        try
        {
            var bitmap = loader.Load(path, 20);
            var again = loader.Load(path, 20);

            Assert.NotNull(bitmap);
            Assert.Equal(20, bitmap!.PixelSize.Width);
            Assert.Same(bitmap, again);
            loader.Release(bitmap);
            loader.Release(again);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Four gigabytes caps a 4K request at 1920 and keeps only two cached stills.
    /// </summary>
    [AvaloniaFact]
    public void Low_ram_caps_the_decode_and_drops_the_oldest_still()
    {
        var first = WritePng(64, 16);
        var second = WritePng(64, 16);
        var third = WritePng(64, 16);
        var loader = new StillImageLoader(() => 4L * 1024 * 1024 * 1024);
        try
        {
            var wide = loader.Load(first, 3840);
            Assert.Equal(ImageMemoryBudget.LowRamWidth, wide!.PixelSize.Width);
            loader.Release(wide);

            var oldest = loader.Load(first, 16);
            loader.Release(oldest);
            var kept = loader.Load(second, 16);
            loader.Release(kept);
            var newest = loader.Load(third, 16);
            loader.Release(newest);

            var reloaded = loader.Load(first, 16);
            Assert.NotSame(oldest, reloaded);
            loader.Release(reloaded);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
            File.Delete(third);
        }
    }

    /// <summary>
    /// The idle wallpaper shows at the screen decode width, hides for a playlist image and a video, and returns when the video stops.
    /// </summary>
    [AvaloniaFact]
    public void Idle_background_follows_the_audience_and_uses_the_screen_width()
    {
        var background = WritePng(120, 40);
        var playlist = WritePng(80, 40);
        try
        {
            var audience = new AudienceViewModel();
            var window = new MediaWindow { DataContext = audience, Width = 400, Height = 300 };
            window.AttachOverlay(new AudienceOverlayViewModel(
                new SilentPlayback(),
                Appearance(background, enabled: true),
                new ImmediateScheduler(),
                _ => true));
            window.Show();

            var idle = window.FindControl<ImageViewer>("IdleImage")!;
            var expected = ImageMemoryBudget.DecodeWidth(window.StillDecodeWidth, ImageMemoryBudget.AvailableBytes());
            Assert.True(idle.IsVisible);
            Assert.Equal(expected, idle.DecodedWidth);

            audience.Show(playlist);
            var shown = window.FindControl<ImageViewer>("ImgViewer")!;
            Assert.False(idle.IsVisible);
            Assert.True(shown.IsVisible);
            Assert.Equal(expected, shown.DecodedWidth);

            audience.Show("sermon.mp4");
            Assert.False(idle.IsVisible);
            Assert.False(shown.IsVisible);

            audience.StopVideo();
            Assert.True(idle.IsVisible);
            Assert.Equal(expected, idle.DecodedWidth);
            window.Shutdown();
        }
        finally
        {
            File.Delete(background);
            File.Delete(playlist);
        }
    }

    /// <summary>
    /// A disabled background leaves the idle image hidden.
    /// </summary>
    [AvaloniaFact]
    public void A_disabled_background_stays_hidden()
    {
        var background = WritePng(32, 16);
        try
        {
            var window = new MediaWindow
            {
                DataContext = new AudienceViewModel(),
                Width = 400,
                Height = 300
            };
            window.AttachOverlay(new AudienceOverlayViewModel(
                new SilentPlayback(),
                Appearance(background, enabled: false),
                new ImmediateScheduler(),
                _ => true));
            window.Show();

            Assert.False(window.FindControl<ImageViewer>("IdleImage")!.IsVisible);
            window.Shutdown();
        }
        finally
        {
            File.Delete(background);
        }
    }

    /// <summary>
    /// The operator miniature decodes to its own width, so it does not keep a second full-size photo.
    /// </summary>
    [AvaloniaFact]
    public void The_preview_decodes_to_the_control_width()
    {
        var path = WritePng(200, 40);
        try
        {
            var surface = new VideoSurface { Width = 40, Height = 24 };
            var window = new Window { Content = surface, Width = 40, Height = 24 };
            window.Show();
            surface.UpdateLayout();

            surface.ShowStill(path);

            var scale = window.RenderScaling <= 0 ? 1 : window.RenderScaling;
            var requested = (int)Math.Round(surface.Bounds.Width * scale);
            if (requested <= 0)
                requested = ImageMemoryBudget.PreviewFallbackWidth;

            Assert.Equal(
                ImageMemoryBudget.DecodeWidth(requested, ImageMemoryBudget.AvailableBytes()),
                surface.FrameWidth);
            Assert.True(surface.FrameWidth < 200);
            window.Close();
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static AudienceAppearance Appearance(string path, bool enabled)
    {
        var store = new MemorySettings();
        store.Set(SettingKeys.EnableBackgroundImage, enabled ? "True" : "False");
        store.Set(SettingKeys.BackgroundImagePath, path);
        return AudienceAppearance.Read(store);
    }

    // Headless bitmap Save does not write a file, so the fixture is a real PNG.
    private static string WritePng(int width, int height)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        var stride = width * 3 + 1;
        var raw = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var row = y * stride;
            for (var x = 0; x < width; x++)
            {
                var pixel = row + 1 + (x * 3);
                raw[pixel] = 32;
                raw[pixel + 1] = 64;
                raw[pixel + 2] = 96;
            }
        }

        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        WriteChunk(file, "IHDR", Header(width, height));
        WriteChunk(file, "IDAT", Zlib(raw));
        WriteChunk(file, "IEND", []);
        return path;
    }

    private static byte[] Header(int width, int height)
    {
        var header = new byte[13];
        WriteInt(header, 0, width);
        WriteInt(header, 4, height);
        header[8] = 8;
        header[9] = 2;
        return header;
    }

    private static byte[] Zlib(byte[] raw)
    {
        using var output = new MemoryStream();
        output.WriteByte(0x78);
        output.WriteByte(0x01);
        using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, leaveOpen: true))
            deflate.Write(raw, 0, raw.Length);

        var checksum = Adler(raw);
        output.WriteByte((byte)(checksum >> 24));
        output.WriteByte((byte)(checksum >> 16));
        output.WriteByte((byte)(checksum >> 8));
        output.WriteByte((byte)checksum);
        return output.ToArray();
    }

    private static void WriteChunk(Stream file, string type, byte[] data)
    {
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        var length = new byte[4];
        WriteInt(length, 0, data.Length);
        file.Write(length);
        file.Write(typeBytes);
        file.Write(data);
        var signed = new byte[typeBytes.Length + data.Length];
        typeBytes.CopyTo(signed, 0);
        data.CopyTo(signed, typeBytes.Length);
        var crc = new byte[4];
        WriteInt(crc, 0, (int)Crc(signed));
        file.Write(crc);
    }

    private static void WriteInt(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint Crc(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }

    private static uint Adler(byte[] data)
    {
        uint a = 1;
        uint b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }

        return (b << 16) | a;
    }

    private sealed class MemorySettings : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public event EventHandler<SettingChangedEventArgs>? SettingChanged
        {
            add { }
            remove { }
        }

        public void Set(string key, string value) => _values[key] = value;

        public string GetSetting(string key, string defaultValue = "") =>
            _values.TryGetValue(key, out var value) ? value : defaultValue;

        public void SetSetting(string key, string value) => _values[key] = value;
    }

    private sealed class SilentPlayback : IPlaybackService
    {
        public bool IsPlaying => false;

        public event EventHandler? PlaybackStateChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<string?>? NowPlayingChanged
        {
            add { }
            remove { }
        }

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
        }

        public void Stop()
        {
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => 0;

        public void SetTime(long time)
        {
        }

        public long GetDuration() => 0;

        public void Dispose()
        {
        }
    }
}
