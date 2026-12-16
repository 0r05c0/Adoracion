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
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Maps a window message to a thumbnail button. Button ids sit above the menu command range.
/// </summary>
internal static class ThumbnailCommand
{
    /// <summary>Gets <c>WM_COMMAND</c>.</summary>
    internal const uint CommandMessage = 0x0111;

    /// <summary>Gets <c>THBN_CLICKED</c>.</summary>
    internal const uint Clicked = 0x1800;

    // Above typical menu command ids, so a thumbnail click is not treated as a menu item.
    private const ushort IdBase = 0x4D10;

    /// <summary>
    /// Returns the shell id for <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The button.</param>
    /// <returns>The id stored in the thumbnail button and reported in <c>WM_COMMAND</c>.</returns>
    internal static ushort ShellId(ThumbnailButtonId id) => (ushort)(IdBase + (int)id);

    /// <summary>
    /// Returns the button for a thumbnail click, or null when the message is not one of the four buttons.
    /// </summary>
    /// <param name="message">The window message.</param>
    /// <param name="wParam">The message word. <c>HIWORD</c> is the notification and <c>LOWORD</c> is the button id.</param>
    /// <returns>The button, or null.</returns>
    internal static ThumbnailButtonId? Decode(uint message, nuint wParam)
    {
        if (message != CommandMessage)
            return null;

        var packed = (uint)wParam;
        if ((packed >> 16) != Clicked)
            return null;

        var index = (packed & 0xFFFF) - IdBase;
        if (index > (uint)ThumbnailButtonId.Next)
            return null;

        return (ThumbnailButtonId)index;
    }
}

/// <summary>
/// The native thumbnail button. Pack 8 aligns the icon pointer and rounds the struct to 8 bytes, which is 552 bytes on 64-bit.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
internal struct ThumbButton
{
    /// <summary>Gets or sets which fields the shell reads.</summary>
    public uint Mask;

    /// <summary>Gets or sets the button id.</summary>
    public uint Id;

    /// <summary>Gets or sets the image-list index. This toolbar uses an icon instead.</summary>
    public uint Bitmap;

    /// <summary>Gets or sets the icon handle.</summary>
    public nint Icon;

    /// <summary>Gets or sets the tooltip text, 260 UTF-16 characters including the terminator.</summary>
    public TipText Tip;

    /// <summary>Gets or sets the button flags.</summary>
    public uint Flags;

    /// <summary>
    /// Writes <paramref name="text"/> into the tooltip, truncated to 259 characters.
    /// </summary>
    /// <param name="text">The tooltip. Null is stored as an empty string.</param>
    public void WriteTip(string? text)
    {
        var value = text ?? string.Empty;
        var count = Math.Min(value.Length, 259);
        for (var index = 0; index < count; index++)
            Tip[index] = value[index];

        Tip[count] = '\0';
    }
}

/// <summary>
/// 260 UTF-16 characters. The shell tooltip field is this wide.
/// </summary>
[InlineArray(260)]
internal struct TipText
{
    private char _character;
}
