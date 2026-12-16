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

namespace Adoracion.App.Services;

/// <summary>
/// Shell and GDI calls used only by the Windows thumbnail toolbar.
/// </summary>
internal static partial class TaskbarNative
{
    internal static readonly Guid ClsidTaskbarList = new("56FDF344-FD6D-11d0-958A-006097C9A090");

    internal static readonly Guid IidTaskbarList3 = new("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF");

    internal const uint InprocServer = 1;

    internal const uint MaskIcon = 0x2;

    internal const uint MaskTooltip = 0x4;

    internal const uint MaskFlags = 0x8;

    internal const uint FlagDisabled = 0x1;

    internal const uint FlagHidden = 0x8;

    [LibraryImport("ole32")]
    internal static partial int CoCreateInstance(
        in Guid rclsid,
        nint pUnkOuter,
        uint dwClsContext,
        in Guid riid,
        out nint ppv);

    [LibraryImport("user32", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint RegisterWindowMessage(string message);

    [LibraryImport("user32")]
    internal static partial int DestroyIcon(nint icon);

    [LibraryImport("user32")]
    internal static partial nint CreateIconIndirect(in IconInfo info);

    [LibraryImport("gdi32")]
    internal static partial nint CreateDIBSection(
        nint hdc,
        in BitmapInfo info,
        uint usage,
        out nint bits,
        nint section,
        uint offset);

    [LibraryImport("gdi32")]
    internal static partial nint CreateBitmap(int width, int height, uint planes, uint bitCount, nint bits);

    [LibraryImport("gdi32")]
    internal static partial int DeleteObject(nint obj);

    [StructLayout(LayoutKind.Sequential)]
    internal struct IconInfo
    {
        public int IsIcon;
        public uint HotspotX;
        public uint HotspotY;
        public nint Mask;
        public nint Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfo
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint ImageSize;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ColorsUsed;
        public uint ColorsImportant;
    }
}
