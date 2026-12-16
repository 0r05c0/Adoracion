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
using Avalonia.Controls;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Publishes the session to the Windows media flyout of the operator window.
/// A missing export or a failed activation leaves the integration off.
/// </summary>
public sealed class WindowsSystemMediaService : ISystemMediaService
{
    // IInspectable occupies slots 0-5. ISystemMediaTransportControls follows.
    private const int SlotPutStatus = 7;
    private const int SlotGetUpdater = 8;
    private const int SlotPutEnabled = 11;
    private const int SlotPutPlay = 13;
    private const int SlotPutStop = 15;
    private const int SlotPutPause = 17;
    private const int SlotPutRecord = 19;
    private const int SlotPutFastForward = 21;
    private const int SlotPutRewind = 23;
    private const int SlotPutPrevious = 25;
    private const int SlotPutNext = 27;
    private const int SlotPutChannelUp = 29;
    private const int SlotPutChannelDown = 31;
    private const int SlotAddButton = 32;
    private const int SlotRemoveButton = 33;

    // ISystemMediaTransportControls2.
    private const int SlotPutRate = 11;
    private const int SlotUpdateTimeline = 12;
    private const int SlotAddPosition = 13;
    private const int SlotRemovePosition = 14;

    private const int SlotPutType = 7;
    private const int SlotPutThumbnail = 11;
    private const int SlotGetMusic = 12;
    private const int SlotClearAll = 16;
    private const int SlotUpdate = 17;
    private const int SlotPutTitle = 7;
    private const int SlotPutArtist = 11;
    private const int SlotPutAlbum = 7;

    private const int StatusClosed = 0;
    private const int StatusStopped = 2;
    private const int StatusPlaying = 3;
    private const int StatusPaused = 4;
    private const int TypeMusic = 1;

    private Window? _window;
    private SystemMediaSnapshot? _latest;
    private bool _cleared = true;
    private bool _failed;
    private nint _controls;
    private nint _controls2;
    private ShellHandler? _buttons;
    private ShellHandler? _position;
    private long _buttonToken;
    private long _positionToken;

    /// <inheritdoc />
    public event EventHandler<SystemMediaCommand>? CommandRequested;

    /// <summary>
    /// Hooks <paramref name="window"/> once it has a Win32 handle. The composition root calls this from the
    /// operator window's opened handler. The audience window and the splash are not bound.
    /// </summary>
    /// <param name="window">The operator window.</param>
    public void Bind(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows() || _window is not null || _failed)
            return;

        var handle = window.TryGetPlatformHandle()?.Handle ?? 0;
        if (handle == 0)
            return;

        _window = window;
        window.Closed += OnClosed;
        WindowsMediaIdentity.EnsureShortcut();
        WindowsMediaIdentity.Stamp(handle);
        try
        {
            Attach(handle);
        }
        catch (Exception)
        {
            // A missing combase export leaves the flyout off. Playback continues.
            _failed = true;
            Detach();
        }
    }

    /// <inheritdoc />
    public void Publish(SystemMediaSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _latest = snapshot;
        _cleared = false;
        Push();
    }

    /// <inheritdoc />
    public void Clear()
    {
        _latest = null;
        _cleared = true;
        if (_controls == 0 || _failed)
            return;

        try
        {
            ApplyClosed();
        }
        catch (Exception)
        {
            _failed = true;
        }
    }

    /// <summary>
    /// Returns whether <paramref name="path"/> may be sent as flyout art.
    /// PNG and JPEG only, and the file is at most 1 MB.
    /// </summary>
    /// <param name="path">The art path from the snapshot.</param>
    /// <param name="length">The file length in bytes.</param>
    /// <returns>True when the adapter should read the file.</returns>
    internal static bool AcceptsArt(string? path, long length)
    {
        if (string.IsNullOrWhiteSpace(path) || length <= 0 || length > MediaControlsNative.MaxArtBytes)
            return false;

        var extension = Path.GetExtension(path);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_window is not null)
            _window.Closed -= OnClosed;

        _window = null;
        Detach();
    }

    private void Attach(nint hwnd)
    {
        // Avalonia already initialized COM on this thread. Calling CoInitializeEx again would change the apartment.
        var className = MediaControlsNative.CreateString("Windows.Media.SystemMediaTransportControls");
        if (className == 0)
        {
            _failed = true;
            return;
        }

        nint factory = 0;
        try
        {
            var hr = MediaControlsNative.RoGetActivationFactory(className, in MediaControlsNative.IidInterop, out factory);
            if (hr < 0 || factory == 0)
            {
                _failed = true;
                return;
            }

            hr = MediaControlsNative.GetForWindow(factory, hwnd, in MediaControlsNative.IidControls, out var controls);
            if (hr < 0 || controls == 0)
            {
                _failed = true;
                return;
            }

            _controls = controls;
            _controls2 = MediaControlsNative.Query(controls, in MediaControlsNative.IidControls2);
            Subscribe();
            Push();
        }
        finally
        {
            MediaControlsNative.DeleteString(className);
            MediaControlsNative.Release(factory);
        }
    }

    private void Subscribe()
    {
        _buttons = ShellHandler.Create(MediaControlsNative.IidButtonHandler, OnButton);
        if (AddHandler(_controls, SlotAddButton, _buttons.Pointer, out _buttonToken) < 0)
        {
            _buttons.Destroy();
            _buttons = null;
        }

        if (_controls2 == 0)
            return;

        _position = ShellHandler.Create(MediaControlsNative.IidPositionHandler, OnPosition);
        if (AddHandler(_controls2, SlotAddPosition, _position.Pointer, out _positionToken) < 0)
        {
            _position.Destroy();
            _position = null;
        }
    }

    private void Detach()
    {
        if (_controls != 0 && _buttons is not null)
            RemoveHandler(_controls, SlotRemoveButton, _buttonToken);

        if (_controls2 != 0 && _position is not null)
            RemoveHandler(_controls2, SlotRemovePosition, _positionToken);

        _buttons?.Destroy();
        _position?.Destroy();
        _buttons = null;
        _position = null;
        MediaControlsNative.Release(_controls2);
        MediaControlsNative.Release(_controls);
        _controls2 = 0;
        _controls = 0;
    }

    private void Push()
    {
        if (_failed || _controls == 0 || _cleared || _latest is null)
            return;

        try
        {
            Apply(_latest);
        }
        catch (Exception)
        {
            _failed = true;
        }
    }

    private void Apply(SystemMediaSnapshot snapshot)
    {
        PutBool(_controls, SlotPutEnabled, true);
        PutInt(_controls, SlotPutStatus, Status(snapshot.State));
        PutBool(_controls, SlotPutPlay, snapshot.CanPlay);
        PutBool(_controls, SlotPutPause, snapshot.CanPause);
        PutBool(_controls, SlotPutStop, snapshot.CanStop);
        PutBool(_controls, SlotPutPrevious, snapshot.CanGoPrevious);
        PutBool(_controls, SlotPutNext, snapshot.CanGoNext);
        PutBool(_controls, SlotPutRecord, false);
        PutBool(_controls, SlotPutFastForward, false);
        PutBool(_controls, SlotPutRewind, false);
        PutBool(_controls, SlotPutChannelUp, false);
        PutBool(_controls, SlotPutChannelDown, false);
        UpdateDisplay(snapshot);
        UpdateTimeline(snapshot);
    }

    private void ApplyClosed()
    {
        PutInt(_controls, SlotPutStatus, StatusClosed);
        PutBool(_controls, SlotPutPlay, false);
        PutBool(_controls, SlotPutPause, false);
        PutBool(_controls, SlotPutStop, false);
        PutBool(_controls, SlotPutPrevious, false);
        PutBool(_controls, SlotPutNext, false);
        PutBool(_controls, SlotPutRecord, false);
        PutBool(_controls, SlotPutFastForward, false);
        PutBool(_controls, SlotPutRewind, false);
        PutBool(_controls, SlotPutChannelUp, false);
        PutBool(_controls, SlotPutChannelDown, false);
        PutBool(_controls, SlotPutEnabled, false);
        var updater = GetObject(_controls, SlotGetUpdater);
        if (updater == 0)
            return;

        try
        {
            Call(updater, SlotClearAll);
            Call(updater, SlotUpdate);
        }
        finally
        {
            MediaControlsNative.Release(updater);
        }
    }

    private void UpdateDisplay(SystemMediaSnapshot snapshot)
    {
        var updater = GetObject(_controls, SlotGetUpdater);
        if (updater == 0)
            return;

        try
        {
            Call(updater, SlotClearAll);
            PutInt(updater, SlotPutType, TypeMusic);
            var music = GetObject(updater, SlotGetMusic);
            if (music != 0)
            {
                try
                {
                    PutString(music, SlotPutTitle, snapshot.Title);
                    if (!string.IsNullOrEmpty(snapshot.Artist))
                        PutString(music, SlotPutArtist, snapshot.Artist);

                    if (!string.IsNullOrEmpty(snapshot.Album))
                    {
                        var music2 = MediaControlsNative.Query(music, in MediaControlsNative.IidMusic2);
                        if (music2 != 0)
                        {
                            try
                            {
                                PutString(music2, SlotPutAlbum, snapshot.Album);
                            }
                            finally
                            {
                                MediaControlsNative.Release(music2);
                            }
                        }
                    }
                }
                finally
                {
                    MediaControlsNative.Release(music);
                }
            }

            var art = TryArt(snapshot.ArtPath);
            if (art != 0)
            {
                try
                {
                    PutObject(updater, SlotPutThumbnail, art);
                }
                finally
                {
                    MediaControlsNative.Release(art);
                }
            }

            // Without Update the flyout keeps the previous card.
            Call(updater, SlotUpdate);
        }
        finally
        {
            MediaControlsNative.Release(updater);
        }
    }

    private void UpdateTimeline(SystemMediaSnapshot snapshot)
    {
        if (_controls2 == 0)
            return;

        // A rate of 0 stops the flyout from interpolating through a pause.
        PutDouble(_controls2, SlotPutRate, snapshot.State == SystemPlaybackState.Playing ? 1d : 0d);
        var timeline = Activate("Windows.Media.SystemMediaTransportControlsTimelineProperties", in MediaControlsNative.IidTimeline);
        if (timeline == 0)
            return;

        try
        {
            var end = Ticks(snapshot.DurationMs);
            PutLong(timeline, 7, 0);
            PutLong(timeline, 9, end);
            PutLong(timeline, 11, 0);
            PutLong(timeline, 13, snapshot.CanSeek ? end : 0);
            PutLong(timeline, 15, Ticks(snapshot.PositionMs));
            PutObject(_controls2, SlotUpdateTimeline, timeline);
        }
        finally
        {
            MediaControlsNative.Release(timeline);
        }
    }

    private static nint TryArt(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                return 0;

            var info = new FileInfo(path);
            if (!AcceptsArt(path, info.Exists ? info.Length : 0))
                return 0;

            var bytes = File.ReadAllBytes(path);
            if (!AcceptsArt(path, bytes.Length))
                return 0;

            return MediaControlsNative.StreamReference(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or EntryPointNotFoundException or DllNotFoundException)
        {
            return 0;
        }
    }

    private static nint Activate(string className, in Guid iid)
    {
        var name = MediaControlsNative.CreateString(className);
        if (name == 0)
            return 0;

        try
        {
            if (MediaControlsNative.RoActivateInstance(name, out var instance) < 0 || instance == 0)
                return 0;

            var queried = MediaControlsNative.Query(instance, in iid);
            MediaControlsNative.Release(instance);
            return queried;
        }
        finally
        {
            MediaControlsNative.DeleteString(name);
        }
    }

    private void OnButton(nint args)
    {
        if (GetInt(args, 6, out var button) < 0)
            return;

        var kind = SystemMediaButtons.Decode(button);
        if (kind is null)
            return;

        CommandRequested?.Invoke(this, new SystemMediaCommand(kind.Value));
    }

    private void OnPosition(nint args)
    {
        // The requested position is a WinRT TimeSpan, in 100-nanosecond ticks.
        if (GetLong(args, 6, out var ticks) < 0)
            return;

        var milliseconds = ticks / 10_000;
        if (milliseconds < 0)
            milliseconds = 0;

        CommandRequested?.Invoke(this, new SystemMediaCommand(SystemMediaCommandKind.Seek, milliseconds));
    }

    private static int Status(SystemPlaybackState state) => state switch
    {
        SystemPlaybackState.Playing => StatusPlaying,
        SystemPlaybackState.Paused => StatusPaused,
        _ => StatusStopped
    };

    private static long Ticks(long milliseconds) =>
        milliseconds <= 0 ? 0 : milliseconds * 10_000;

    private static int Call(nint com, int slot)
    {
        var call = Slot<NoArgCall>(com, slot);
        return call(com);
    }

    private static int PutInt(nint com, int slot, int value)
    {
        var call = Slot<IntCall>(com, slot);
        return call(com, value);
    }

    private static int PutBool(nint com, int slot, bool value)
    {
        var call = Slot<BoolCall>(com, slot);
        return call(com, value ? (byte)1 : (byte)0);
    }

    private static int PutLong(nint com, int slot, long value)
    {
        var call = Slot<LongCall>(com, slot);
        return call(com, value);
    }

    private static int PutDouble(nint com, int slot, double value)
    {
        var call = Slot<DoubleCall>(com, slot);
        return call(com, value);
    }

    private static int PutObject(nint com, int slot, nint value)
    {
        var call = Slot<ObjectCall>(com, slot);
        return call(com, value);
    }

    private static int PutString(nint com, int slot, string value)
    {
        var handle = MediaControlsNative.CreateString(value);
        try
        {
            var call = Slot<ObjectCall>(com, slot);
            return call(com, handle);
        }
        finally
        {
            MediaControlsNative.DeleteString(handle);
        }
    }

    private static nint GetObject(nint com, int slot)
    {
        var call = Slot<GetObjectCall>(com, slot);
        return call(com, out var result) < 0 ? 0 : result;
    }

    private static int GetInt(nint com, int slot, out int value)
    {
        var call = Slot<GetIntCall>(com, slot);
        return call(com, out value);
    }

    private static int GetLong(nint com, int slot, out long value)
    {
        var call = Slot<GetLongCall>(com, slot);
        return call(com, out value);
    }

    private static int AddHandler(nint com, int slot, nint handler, out long token)
    {
        var call = Slot<AddHandlerCall>(com, slot);
        return call(com, handler, out token);
    }

    private static int RemoveHandler(nint com, int slot, long token)
    {
        var call = Slot<RemoveHandlerCall>(com, slot);
        return call(com, token);
    }

    private static T Slot<T>(nint com, int slot) where T : Delegate
    {
        var table = Marshal.ReadIntPtr(com);
        var method = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NoArgCall(nint self);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int IntCall(nint self, int value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int BoolCall(nint self, byte value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int LongCall(nint self, long value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int DoubleCall(nint self, double value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int ObjectCall(nint self, nint value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int GetObjectCall(nint self, out nint result);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int GetIntCall(nint self, out int value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int GetLongCall(nint self, out long value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int AddHandlerCall(nint self, nint handler, out long token);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int RemoveHandlerCall(nint self, long token);

    private sealed class ShellHandler
    {
        private static readonly QueryDelegate QueryInterface = Query;
        private static readonly CountDelegate AddReference = AddRef;
        private static readonly CountDelegate ReleaseReference = Release;
        private static readonly InvokeDelegate InvokeHandler = Invoke;
        private static readonly nint Vtable = BuildVtable();

        private readonly Guid _iid;
        private readonly Action<nint> _invoke;
        private GCHandle _handle;
        private nint _self;
        private int _refs = 1;

        private ShellHandler(Guid iid, Action<nint> invoke)
        {
            _iid = iid;
            _invoke = invoke;
            _handle = GCHandle.Alloc(this);
            _self = Marshal.AllocHGlobal(IntPtr.Size * 2);
            Marshal.WriteIntPtr(_self, Vtable);
            Marshal.WriteIntPtr(_self, IntPtr.Size, GCHandle.ToIntPtr(_handle));
        }

        public nint Pointer => _self;

        public static ShellHandler Create(Guid iid, Action<nint> invoke) => new(iid, invoke);

        /// <summary>
        /// Drops the reference this process holds. The object is freed when the shell has released it too.
        /// </summary>
        public void Destroy()
        {
            if (_self != 0)
                Release(_self);
        }

        private static nint BuildVtable()
        {
            var slots = new[]
            {
                Marshal.GetFunctionPointerForDelegate(QueryInterface),
                Marshal.GetFunctionPointerForDelegate(AddReference),
                Marshal.GetFunctionPointerForDelegate(ReleaseReference),
                Marshal.GetFunctionPointerForDelegate(InvokeHandler)
            };
            var memory = Marshal.AllocHGlobal(IntPtr.Size * slots.Length);
            Marshal.Copy(slots, 0, memory, slots.Length);
            return memory;
        }

        private static int Query(nint self, ref Guid iid, out nint result)
        {
            var handler = From(self);
            if (iid == MediaControlsNative.IidUnknown || iid == MediaControlsNative.IidAgile || iid == handler._iid)
            {
                AddRef(self);
                result = self;
                return 0;
            }

            result = 0;
            return unchecked((int)0x80004002);
        }

        private static uint AddRef(nint self)
        {
            var handler = From(self);
            return (uint)System.Threading.Interlocked.Increment(ref handler._refs);
        }

        private static uint Release(nint self)
        {
            var handler = From(self);
            var refs = System.Threading.Interlocked.Decrement(ref handler._refs);
            if (refs == 0)
                handler.Free();

            return (uint)Math.Max(refs, 0);
        }

        private static int Invoke(nint self, nint sender, nint args)
        {
            try
            {
                From(self)._invoke(args);
            }
            catch (Exception)
            {
                // A shell callback must not throw across the COM boundary.
            }

            return 0;
        }

        private static ShellHandler From(nint self)
        {
            var handle = GCHandle.FromIntPtr(Marshal.ReadIntPtr(self, IntPtr.Size));
            return (ShellHandler)handle.Target!;
        }

        private void Free()
        {
            var self = System.Threading.Interlocked.Exchange(ref _self, IntPtr.Zero);
            if (self != 0)
                Marshal.FreeHGlobal(self);

            if (_handle.IsAllocated)
                _handle.Free();
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int QueryDelegate(nint self, ref Guid iid, out nint result);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate uint CountDelegate(nint self);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int InvokeDelegate(nint self, nint sender, nint args);
    }
}
