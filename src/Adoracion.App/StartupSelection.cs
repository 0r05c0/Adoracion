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
using Adoracion.Core.Updates;

namespace Adoracion.App;

/// <summary>
/// Names the adapters for this operating system. The app registers these names at startup.
/// </summary>
public static class StartupSelection
{
    /// <summary>Gets the Windows native engine.</summary>
    public const string MediaFoundation = "MediaFoundation";

    /// <summary>Gets the Linux native engine.</summary>
    public const string GStreamer = "GStreamer";

    /// <summary>Gets the optional LibVLC engine.</summary>
    public const string LibVlc = "LibVLC";

    /// <summary>Gets the Windows drive and file-reveal adapters.</summary>
    public const string Windows = "Windows";

    /// <summary>Gets the Linux drive and file-reveal adapters.</summary>
    public const string Linux = "Linux";

    /// <summary>Gets the adapter that does nothing.</summary>
    public const string Null = "Null";

    /// <summary>
    /// Returns the engine for <paramref name="active"/>. Native is Media Foundation on Windows and GStreamer elsewhere.
    /// </summary>
    /// <param name="active">The choice from the saved setting and LibVLC detection.</param>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <returns>The engine name.</returns>
    public static string Engine(MediaEngineKind active, bool windows) =>
        active == MediaEngineKind.LibVlc ? LibVlc : windows ? MediaFoundation : GStreamer;

    /// <summary>
    /// Returns the drive adapter for this operating system.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <returns>Windows or Linux.</returns>
    public static string Drives(bool windows) => windows ? Windows : Linux;

    /// <summary>
    /// Returns the file-reveal adapter for this operating system.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <returns>Windows or Linux.</returns>
    public static string Reveal(bool windows) => windows ? Windows : Linux;

    /// <summary>
    /// Returns the thumbnail toolbar for this operating system. Linux and macOS use the null service.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <returns>Windows, or the null service.</returns>
    public static string ThumbnailToolbar(bool windows) => windows ? Windows : Null;

    /// <summary>
    /// Returns the system media adapter. Windows uses the media flyout, Linux uses MPRIS, and macOS uses the null service.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <param name="linux">True when the process is running on Linux.</param>
    /// <returns>Windows, Linux, or the null service.</returns>
    public static string SystemMedia(bool windows, bool linux) =>
        windows ? Windows : linux ? Linux : Null;

    /// <summary>
    /// Returns the access-point adapter. Flatpak and macOS use the adapter that refuses. The HTTP host still runs.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <param name="linux">True when the process is running on Linux.</param>
    /// <param name="flatpak">True when <c>FLATPAK_ID</c> is set.</param>
    /// <returns>Windows, Linux, or the null service.</returns>
    public static string AccessPoint(bool windows, bool linux, bool flatpak)
    {
        if (flatpak)
            return Null;

        if (windows)
            return Windows;

        return linux ? Linux : Null;
    }

    /// <summary>
    /// Returns the update channel. A Flatpak id wins, because that build does not install over itself.
    /// </summary>
    /// <param name="windows">True when the process is running on Windows.</param>
    /// <param name="flatpakId">The <c>FLATPAK_ID</c> value. Empty means this is not a Flatpak.</param>
    /// <returns>Windows, Linux, or Flatpak.</returns>
    public static UpdateChannel Updates(bool windows, string? flatpakId) =>
        string.IsNullOrEmpty(flatpakId)
            ? windows ? UpdateChannel.Windows : UpdateChannel.Linux
            : UpdateChannel.Flatpak;
}
