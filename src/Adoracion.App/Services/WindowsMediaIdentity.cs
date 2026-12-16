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
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Adoracion.App.Services;

/// <summary>
/// Names this process for the Windows media flyout. An unpackaged process with no
/// AppUserModelID shows up as "Unknown app". The shell reads the name from a Start Menu
/// shortcut that carries the same id.
/// </summary>
internal static partial class WindowsMediaIdentity
{
    /// <summary>Gets the id the process, the window, and the shortcut share.</summary>
    internal const string AppUserModelId = "Adoracion.Adoracion";

    /// <summary>Gets the name the media flyout shows.</summary>
    internal const string DisplayName = "Adoracion";

    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");

    private static readonly Guid IidShellLink = new("000214F9-0000-0000-C000-000000000046");

    private static readonly Guid IidPersistFile = new("0000010B-0000-0000-C000-000000000046");

    private static readonly Guid IidPropertyStore = new("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");

    private static readonly Guid AppUserModel = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

    private const int ClsctxInprocServer = 1;

    private const ushort VtLpWstr = 31;

    private const uint AppUserModelIdPid = 5;

    private const uint RelaunchDisplayNamePid = 4;

    private const uint ShellAssociationChanged = 0x08000000;

    private static int _prepared;

    private static int _shortcutReady;

    /// <summary>
    /// Registers the process id before any window exists. The composition root calls this from <c>Main</c>.
    /// A window created earlier keeps the generic name. The Start Menu shortcut is
    /// <see cref="EnsureShortcut"/>, which Main calls after the plain splash card is visible.
    /// </summary>
    internal static void Prepare()
    {
        if (!OperatingSystem.IsWindows())
            return;

        if (System.Threading.Interlocked.Exchange(ref _prepared, 1) != 0)
            return;

        try
        {
            SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }

        try
        {
            WriteDisplayName();
        }
        catch (Exception)
        {
            // A registry miss leaves the shortcut as the name source.
        }
    }

    /// <summary>
    /// Writes the Start Menu shortcut when it is not there yet. Safe to call again.
    /// </summary>
    internal static void EnsureShortcut()
    {
        if (!OperatingSystem.IsWindows() || System.Threading.Volatile.Read(ref _shortcutReady) != 0)
            return;

        try
        {
            if (WriteShortcut())
                System.Threading.Volatile.Write(ref _shortcutReady, 1);
        }
        catch (Exception)
        {
            // Playback continues. The flyout keeps the generic name when the shortcut cannot be written.
        }
    }

    /// <summary>
    /// Stamps <paramref name="hwnd"/> with the same id. Zero is ignored.
    /// </summary>
    /// <param name="hwnd">The operator window.</param>
    internal static void Stamp(nint hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == 0)
            return;

        try
        {
            if (SHGetPropertyStoreForWindow(hwnd, in IidPropertyStore, out var store) < 0 || store == 0)
                return;

            try
            {
                WriteProperties(store);
            }
            finally
            {
                MediaControlsNative.Release(store);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }

    /// <summary>
    /// Returns the shortcut path under <paramref name="programsFolder"/>.
    /// </summary>
    /// <param name="programsFolder">The Start Menu Programs folder.</param>
    /// <returns>The link path. Its file name is the flyout label.</returns>
    internal static string ShortcutPath(string programsFolder) =>
        Path.Combine(programsFolder, DisplayName + ".lnk");

    [SupportedOSPlatform("windows")]
    private static void WriteDisplayName()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
            @"Software\Classes\AppUserModelId\" + AppUserModelId);
        key?.SetValue("DisplayName", DisplayName);
    }

    [SupportedOSPlatform("windows")]
    private static bool WriteShortcut()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
            return false;

        var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        if (string.IsNullOrEmpty(programs))
            return false;

        Directory.CreateDirectory(programs);
        if (CoCreateInstance(in ClsidShellLink, 0, ClsctxInprocServer, in IidShellLink, out var link) < 0 || link == 0)
            return false;

        try
        {
            if (InvokeString(link, 20, exe) < 0)
                return false;

            var folder = Path.GetDirectoryName(exe);
            if (!string.IsNullOrEmpty(folder))
                InvokeString(link, 9, folder);

            InvokeString(link, 7, DisplayName);
            InvokeStringInt(link, 17, exe, 0);

            var store = MediaControlsNative.Query(link, in IidPropertyStore);
            if (store == 0)
                return false;

            try
            {
                if (!WriteProperties(store))
                    return false;
            }
            finally
            {
                MediaControlsNative.Release(store);
            }

            var file = MediaControlsNative.Query(link, in IidPersistFile);
            if (file == 0)
                return false;

            try
            {
                var save = DelegateOf<SaveCall>(file, 6);
                if (save(file, ShortcutPath(programs), 1) < 0)
                    return false;
            }
            finally
            {
                MediaControlsNative.Release(file);
            }

            SHChangeNotify(ShellAssociationChanged, 0, 0, 0);
            return true;
        }
        finally
        {
            MediaControlsNative.Release(link);
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool WriteProperties(nint store)
    {
        if (!WriteString(store, AppUserModelIdPid, AppUserModelId))
            return false;

        WriteString(store, RelaunchDisplayNamePid, DisplayName);
        var commit = DelegateOf<HrCall>(store, 7);
        return commit(store) >= 0;
    }

    [SupportedOSPlatform("windows")]
    private static bool WriteString(nint store, uint pid, string value)
    {
        var key = new PropertyKey { FormatId = AppUserModel, PropertyId = pid };
        var text = Marshal.StringToCoTaskMemUni(value);
        try
        {
            var variant = new PropVariant { Vt = VtLpWstr, Pointer = text };
            var set = DelegateOf<SetValueCall>(store, 6);
            return set(store, in key, in variant) >= 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    private static int InvokeString(nint com, int slot, string value)
    {
        var call = DelegateOf<StringCall>(com, slot);
        return call(com, value);
    }

    private static int InvokeStringInt(nint com, int slot, string value, int index)
    {
        var call = DelegateOf<StringIntCall>(com, slot);
        return call(com, value, index);
    }

    private static T DelegateOf<T>(nint com, int slot) where T : Delegate
    {
        var table = Marshal.ReadIntPtr(com);
        var method = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }

    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SetCurrentProcessExplicitAppUserModelID(string appId);

    [LibraryImport("shell32")]
    private static partial int SHGetPropertyStoreForWindow(nint hwnd, in Guid iid, out nint store);

    [LibraryImport("shell32")]
    private static partial void SHChangeNotify(uint eventId, uint flags, nint item1, nint item2);

    [LibraryImport("ole32")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FormatId;

        public uint PropertyId;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)]
        public ushort Vt;

        [FieldOffset(8)]
        public nint Pointer;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int HrCall(nint self);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate int StringCall(nint self, string value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate int StringIntCall(nint self, string value, int index);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate int SaveCall(nint self, string fileName, int remember);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int SetValueCall(nint self, in PropertyKey key, in PropVariant value);
}
