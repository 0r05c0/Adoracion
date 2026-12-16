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
using System.Runtime.InteropServices;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Builds the thumbnail icons. Theme geometries are not these pictures, and a skin does not recolor them.
/// </summary>
internal static class TaskbarIcons
{
    private const int Size = 16;

    /// <summary>
    /// Creates an icon for <paramref name="kind"/>. The caller destroys it.
    /// </summary>
    /// <param name="kind">Which picture to draw.</param>
    /// <returns>The icon handle, or zero when the shell cannot create one.</returns>
    public static nint Create(ThumbnailIconKind kind)
    {
        var pixels = new byte[Size * Size * 4];
        Draw(pixels, kind);
        return FromPixels(pixels);
    }

    /// <summary>
    /// Destroys <paramref name="icon"/> when it is not zero.
    /// </summary>
    /// <param name="icon">The icon handle.</param>
    public static void Destroy(nint icon)
    {
        if (icon != 0)
            TaskbarNative.DestroyIcon(icon);
    }

    private static void Draw(byte[] pixels, ThumbnailIconKind kind)
    {
        switch (kind)
        {
            case ThumbnailIconKind.Play:
                Triangle(pixels, left: false, leftEdge: 5, rightEdge: 12);
                break;
            case ThumbnailIconKind.Pause:
                Bar(pixels, 4, 6, 3, 12);
                Bar(pixels, 10, 12, 3, 12);
                break;
            case ThumbnailIconKind.Stop:
                Bar(pixels, 4, 11, 4, 11);
                break;
            case ThumbnailIconKind.Previous:
                Bar(pixels, 3, 4, 3, 12);
                Triangle(pixels, left: true, leftEdge: 6, rightEdge: 13);
                break;
            default:
                Triangle(pixels, left: false, leftEdge: 3, rightEdge: 10);
                Bar(pixels, 11, 12, 3, 12);
                break;
        }
    }

    private static void Triangle(byte[] pixels, bool left, int leftEdge, int rightEdge)
    {
        const int mid = 8;
        var span = Math.Max(1, rightEdge - leftEdge);
        for (var y = 3; y <= 12; y++)
        {
            var inset = Math.Abs(y - mid) * span / 6;
            var start = left ? leftEdge + inset : leftEdge;
            var end = left ? rightEdge : rightEdge - inset;
            for (var x = start; x <= end; x++)
                Plot(pixels, x, y);
        }
    }

    private static void Bar(byte[] pixels, int left, int right, int top, int bottom)
    {
        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++)
                Plot(pixels, x, y);
        }
    }

    private static void Plot(byte[] pixels, int x, int y)
    {
        if ((uint)x >= Size || (uint)y >= Size)
            return;

        var index = (y * Size + x) * 4;
        pixels[index] = 255;
        pixels[index + 1] = 255;
        pixels[index + 2] = 255;
        pixels[index + 3] = 255;
    }

    private static nint FromPixels(byte[] pixels)
    {
        var info = new TaskbarNative.BitmapInfo
        {
            Size = 40,
            Width = Size,
            Height = -Size,
            Planes = 1,
            BitCount = 32
        };
        var color = TaskbarNative.CreateDIBSection(0, in info, 0, out var bits, 0, 0);
        if (color == 0 || bits == 0)
        {
            if (color != 0)
                TaskbarNative.DeleteObject(color);
            return 0;
        }

        Marshal.Copy(pixels, 0, bits, pixels.Length);
        var maskBytes = new byte[Size * 2];
        var maskBits = Marshal.AllocHGlobal(maskBytes.Length);
        nint mask = 0;
        try
        {
            Marshal.Copy(maskBytes, 0, maskBits, maskBytes.Length);
            mask = TaskbarNative.CreateBitmap(Size, Size, 1, 1, maskBits);
            if (mask == 0)
                return 0;

            var iconInfo = new TaskbarNative.IconInfo
            {
                IsIcon = 1,
                Mask = mask,
                Color = color
            };
            return TaskbarNative.CreateIconIndirect(in iconInfo);
        }
        finally
        {
            Marshal.FreeHGlobal(maskBits);
            if (mask != 0)
                TaskbarNative.DeleteObject(mask);
            TaskbarNative.DeleteObject(color);
        }
    }
}
