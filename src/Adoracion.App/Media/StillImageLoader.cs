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
using Avalonia.Media.Imaging;
using Adoracion.Core.Library;
using Adoracion.Core.Media;

namespace Adoracion.App.Media;

/// <summary>
/// Decodes a still at a target width and keeps a few copies for reuse.
/// The decoder samples the file down, so a large photo never becomes a full-size bitmap.
/// </summary>
public sealed class StillImageLoader
{
    private readonly object _gate = new();
    private readonly List<Entry> _cache = new();
    private readonly List<Lease> _pins = new();
    private readonly MediaPathComparer _paths = MediaPathComparer.ForCurrentSystem();
    private readonly Func<long> _availableBytes;

    /// <summary>
    /// Creates a loader. Tests pass <paramref name="availableBytes"/> so the cap does not follow the machine.
    /// </summary>
    /// <param name="availableBytes">Reports the memory budget. Null uses the runtime value.</param>
    public StillImageLoader(Func<long>? availableBytes = null)
    {
        _availableBytes = availableBytes ?? ImageMemoryBudget.AvailableBytes;
    }

    /// <summary>
    /// Decodes <paramref name="path"/> at <paramref name="requestedWidth"/>, or returns the cached copy.
    /// A missing or unreadable file returns null. The caller releases the bitmap when it stops showing it.
    /// </summary>
    /// <param name="path">The image file.</param>
    /// <param name="requestedWidth">The screen or preview width in pixels.</param>
    /// <returns>The decoded bitmap, or null when the file cannot be shown.</returns>
    public Bitmap? Load(string path, int requestedWidth)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        var available = _availableBytes();
        var width = ImageMemoryBudget.DecodeWidth(requestedWidth, available);

        lock (_gate)
        {
            for (var i = 0; i < _cache.Count; i++)
            {
                if (_cache[i].Width != width || !_paths.Equals(_cache[i].Path, path))
                    continue;

                var hit = _cache[i];
                _cache.RemoveAt(i);
                _cache.Add(hit);
                Pin(hit.Image);
                return hit.Image;
            }
        }

        Bitmap bitmap;
        try
        {
            // DecodeToWidth asks the codec for a smaller sample, then scales to this width.
            using var stream = File.OpenRead(path);
            bitmap = Bitmap.DecodeToWidth(stream, width, BitmapInterpolationMode.HighQuality);
        }
        catch (Exception)
        {
            // A truncated file leaves the screen without a picture instead of taking the window down.
            return null;
        }

        lock (_gate)
        {
            _cache.Add(new Entry(path, width, bitmap));
            Pin(bitmap);
            var limit = ImageMemoryBudget.CacheLimit(available);
            while (_cache.Count > limit)
            {
                var oldest = _cache[0];
                _cache.RemoveAt(0);
                if (UseCount(oldest.Image) == 0)
                    oldest.Image.Dispose();
            }
        }

        return bitmap;
    }

    /// <summary>
    /// Drops one use of <paramref name="bitmap"/>. A copy that is no longer cached or shown is freed.
    /// </summary>
    /// <param name="bitmap">The bitmap returned by <see cref="Load"/>.</param>
    public void Release(Bitmap? bitmap)
    {
        if (bitmap is null)
            return;

        lock (_gate)
        {
            var count = Unpin(bitmap);
            if (count == 0 && !InCache(bitmap))
                bitmap.Dispose();
        }
    }

    private void Pin(Bitmap bitmap)
    {
        for (var i = 0; i < _pins.Count; i++)
        {
            if (!ReferenceEquals(_pins[i].Image, bitmap))
                continue;

            _pins[i] = new Lease(bitmap, _pins[i].Count + 1);
            return;
        }

        _pins.Add(new Lease(bitmap, 1));
    }

    private int Unpin(Bitmap bitmap)
    {
        for (var i = 0; i < _pins.Count; i++)
        {
            if (!ReferenceEquals(_pins[i].Image, bitmap))
                continue;

            var count = _pins[i].Count - 1;
            if (count <= 0)
            {
                _pins.RemoveAt(i);
                return 0;
            }

            _pins[i] = new Lease(bitmap, count);
            return count;
        }

        return 0;
    }

    private int UseCount(Bitmap bitmap)
    {
        for (var i = 0; i < _pins.Count; i++)
        {
            if (ReferenceEquals(_pins[i].Image, bitmap))
                return _pins[i].Count;
        }

        return 0;
    }

    private bool InCache(Bitmap bitmap)
    {
        for (var i = 0; i < _cache.Count; i++)
        {
            if (ReferenceEquals(_cache[i].Image, bitmap))
                return true;
        }

        return false;
    }

    private readonly record struct Entry(string Path, int Width, Bitmap Image);

    private readonly record struct Lease(Bitmap Image, int Count);
}
