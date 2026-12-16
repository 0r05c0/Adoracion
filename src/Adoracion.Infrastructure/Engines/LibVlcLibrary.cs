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

using System.Reflection;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Finds LibVLC and points native loads at that copy. Windows uses the package folder. Linux uses the system soname.
/// </summary>
internal static class LibVlcLibrary
{
    private static string? _prepared;
    private static int _resolver;

    private static readonly string[] LinuxDirectories =
    [
        "/usr/lib/x86_64-linux-gnu",
        "/usr/lib/aarch64-linux-gnu",
        "/usr/lib/arm-linux-gnueabihf",
        "/usr/lib/i386-linux-gnu",
        "/usr/lib/riscv64-linux-gnu",
        "/usr/lib64",
        "/usr/lib",
        "/usr/local/lib64",
        "/usr/local/lib",
        "/lib64",
        "/lib"
    ];

    /// <summary>
    /// Returns the folder that contains both Windows libraries, or null.
    /// </summary>
    /// <param name="contentRoot">The directory that contains the app.</param>
    /// <param name="exists">Returns whether a file exists. The default reads the disk.</param>
    /// <returns>The package folder, or null.</returns>
    public static string? FindWindowsDirectory(string contentRoot, Func<string, bool>? exists = null)
    {
        ArgumentNullException.ThrowIfNull(contentRoot);
        exists ??= File.Exists;
        foreach (var directory in WindowsCandidateDirectories(contentRoot))
        {
            if (exists(Path.Combine(directory, "libvlc.dll")) && exists(Path.Combine(directory, "libvlccore.dll")))
                return directory;
        }

        return null;
    }

    /// <summary>
    /// Lists the Windows folders that can hold the package, the architecture folder first.
    /// </summary>
    /// <param name="contentRoot">The directory that contains the app.</param>
    /// <returns>The candidate folders.</returns>
    public static IEnumerable<string> WindowsCandidateDirectories(string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(contentRoot);
        yield return Path.Combine(contentRoot, "libvlc", ArchitectureFolder());
        yield return Path.Combine(contentRoot, "libvlc");
    }

    /// <summary>
    /// Makes later LibVLC loads use <paramref name="directory"/>. Linux does nothing.
    /// </summary>
    /// <param name="directory">The folder that contains libvlc.dll and libvlccore.dll.</param>
    /// <returns>True when Windows will load LibVLC from that folder.</returns>
    public static bool PrepareWindows(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (!OperatingSystem.IsWindows())
            return false;

        if (!File.Exists(Path.Combine(directory, "libvlc.dll")) || !File.Exists(Path.Combine(directory, "libvlccore.dll")))
            return false;

        RememberSearchPath(directory);
        if (Interlocked.Exchange(ref _resolver, 1) == 0)
            NativeLibrary.SetDllImportResolver(typeof(LibVLC).Assembly, Resolve);

        return true;
    }

    /// <summary>
    /// Lists the system files a Linux install uses for libvlc. The dev symlink <c>libvlc.so</c> is not required.
    /// </summary>
    /// <returns>Absolute paths of <c>libvlc.so.5</c>.</returns>
    public static IEnumerable<string> LinuxLibraryFiles()
    {
        foreach (var directory in LinuxDirectories)
            yield return directory + "/libvlc.so.5";
    }

    /// <summary>
    /// Names LibVLCSharp asks the loader for, in the order a Linux process should try them.
    /// </summary>
    /// <param name="libraryName">The imported library name.</param>
    /// <returns>The soname and the unversioned name, or an empty list for a different library.</returns>
    public static IReadOnlyList<string> LinuxImportCandidates(string libraryName) => libraryName switch
    {
        "libvlc" or "libvlc.so" or "libvlc.so.5" => ["libvlc.so.5", "libvlc.so"],
        "libvlccore" or "libvlccore.so" or "libvlccore.so.9" => ["libvlccore.so.9", "libvlccore.so"],
        _ => []
    };

    /// <summary>
    /// Makes later LibVLC loads use the system soname. Windows does nothing.
    /// </summary>
    /// <returns>True when Linux can load libvlc.</returns>
    public static bool PrepareLinux()
    {
        if (!OperatingSystem.IsLinux())
            return false;

        if (!LinuxImportCandidates("libvlc").Any(name => NativeLibrary.TryLoad(name, out _)))
            return false;

        if (Interlocked.Exchange(ref _resolver, 1) == 0)
            NativeLibrary.SetDllImportResolver(typeof(LibVLC).Assembly, Resolve);

        return true;
    }

    private static string ArchitectureFolder() =>
        RuntimeInformation.ProcessArchitecture == Architecture.X86 ? "win-x86" : "win-x64";

    private static void RememberSearchPath(string directory)
    {
        if (string.Equals(_prepared, directory, StringComparison.OrdinalIgnoreCase))
            return;

        // LoadLibraryW of libvlc.dll still has to find libvlccore.dll by name.
        SetDllDirectory(directory);
        var path = Environment.GetEnvironmentVariable("PATH");
        var prefix = directory + Path.PathSeparator;
        if (path is null || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            Environment.SetEnvironmentVariable("PATH", prefix + path);

        var plugins = Path.Combine(directory, "plugins");
        if (Directory.Exists(plugins))
            Environment.SetEnvironmentVariable("VLC_PLUGIN_PATH", plugins);

        _prepared = directory;
    }

    // Windows: LibVLCSharp preloads with LoadLibraryW, then P/Invoke searches the application directory.
    // The package lives in libvlc/win-x64, so that search reports the DLL is missing.
    // Linux: LibVLCSharp imports "libvlc", and distributions ship the runtime as libvlc.so.5.
    private static IntPtr Resolve(string libraryName, Assembly _, DllImportSearchPath? __)
    {
        if (OperatingSystem.IsLinux())
            return ResolveLinux(libraryName);

        if (_prepared is null)
            return IntPtr.Zero;

        var fileName = libraryName switch
        {
            "libvlc" => "libvlc.dll",
            "libvlccore" => "libvlccore.dll",
            _ => null
        };
        if (fileName is null)
            return IntPtr.Zero;

        if (fileName == "libvlc.dll")
            LoadLibraryW(Path.Combine(_prepared, "libvlccore.dll"));

        return LoadLibraryW(Path.Combine(_prepared, fileName));
    }

    private static IntPtr ResolveLinux(string libraryName)
    {
        foreach (var candidate in LinuxImportCandidates(libraryName))
        {
            if (NativeLibrary.TryLoad(candidate, out var handle))
                return handle;
        }

        return IntPtr.Zero;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string lpPathName);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryW(string lpFileName);
}
