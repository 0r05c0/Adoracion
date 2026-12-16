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
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Controls;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Shows the transport buttons on the Windows taskbar thumbnail of the operator window.
/// </summary>
public sealed class WindowsThumbnailToolbarService : IThumbnailToolbarService
{
    private const int MaxButtons = 7;

    private Window? _window;
    private Win32Properties.CustomWndProcHookCallback? _hook;
    private TaskbarConnection? _shell;
    private ThumbnailButton[]? _buttons;
    private ThumbnailButton[]? _shown;
    private nint _hwnd;
    private uint _taskbarCreated;
    private int _addedCount;
    private bool _added;
    private bool _shellFailed;

    /// <inheritdoc />
    public event EventHandler<ThumbnailButtonId>? ButtonClicked;

    /// <summary>
    /// Hooks <paramref name="window"/> once it has a Win32 handle. Calling the hook earlier drops the callback,
    /// so the composition root calls this from the operator window's opened handler. The audience window and the splash are not bound.
    /// </summary>
    /// <param name="window">The operator window.</param>
    public void Bind(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows() || _window is not null)
            return;

        var handle = window.TryGetPlatformHandle()?.Handle ?? 0;
        if (handle == 0)
            return;

        _window = window;
        _hwnd = handle;
        _hook = OnMessage;
        Win32Properties.AddWndProcHookCallback(window, _hook);
        _taskbarCreated = TaskbarNative.RegisterWindowMessage("TaskbarButtonCreated");
        window.Closed += OnClosed;
        if (!EnsureShell())
            return;

        // Opened can run after TaskbarButtonCreated, so try the add now. A failure is retried when the message arrives.
        Push(hidden: false);
    }

    /// <inheritdoc />
    public void SetButtons(IReadOnlyList<ThumbnailButton> buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        _buttons = Copy(buttons);
        Push(hidden: false);
    }

    /// <inheritdoc />
    public void ClearButtons()
    {
        _buttons = null;
        // A clear before the first add stays empty. The shell has no remove.
        if (!_added)
            return;

        Push(hidden: true);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_window is not null && _hook is not null)
            Win32Properties.RemoveWndProcHookCallback(_window, _hook);

        if (_window is not null)
            _window.Closed -= OnClosed;

        _window = null;
        _hook = null;
        _hwnd = 0;
        _shell?.Dispose();
        _shell = null;
    }

    private nint OnMessage(nint hwnd, uint msg, nint wParam, nint lParam, ref bool handled)
    {
        if (_taskbarCreated != 0 && msg == _taskbarCreated)
        {
            if (EnsureShell())
                Push(hidden: false);
            return 0;
        }

        var id = ThumbnailCommand.Decode(msg, (nuint)wParam);
        if (id is null)
            return 0;

        handled = true;
        ButtonClicked?.Invoke(this, id.Value);
        return 0;
    }

    private bool EnsureShell()
    {
        if (_shell is not null)
            return true;
        if (_shellFailed)
            return false;

        _shell = TaskbarConnection.TryCreate();
        if (_shell is null)
        {
            _shellFailed = true;
            return false;
        }

        // A failed HrInit leaves the toolbar absent and does not throw.
        if (_shell.HrInit() < 0)
        {
            _shell.Dispose();
            _shell = null;
            _shellFailed = true;
            return false;
        }

        return true;
    }

    private void Push(bool hidden)
    {
        var shell = _shell;
        if (shell is null || _hwnd == 0)
            return;

        var source = hidden ? _shown : _buttons;
        if (source is null)
            return;

        if (!_added)
        {
            if (hidden || source.Length == 0 || source.Length > MaxButtons)
                return;
        }
        else if (source.Length != _addedCount)
        {
            return;
        }

        var native = new ThumbButton[source.Length];
        for (var index = 0; index < source.Length; index++)
            native[index] = ToNative(source[index], hidden);

        var memory = IntPtr.Zero;
        try
        {
            memory = CopyButtons(native);
            var hr = _added
                ? shell.UpdateButtons(_hwnd, (uint)native.Length, memory)
                : shell.AddButtons(_hwnd, (uint)native.Length, memory);
            if (hr < 0)
                return;

            // The first successful add is the only add. Later calls, including a clear, update those ids.
            if (!_added)
            {
                _added = true;
                _addedCount = native.Length;
            }

            if (!hidden)
                _shown = source;
        }
        finally
        {
            if (memory != IntPtr.Zero)
                Marshal.FreeHGlobal(memory);
            foreach (var button in native)
                TaskbarIcons.Destroy(button.Icon);
        }
    }

    private static ThumbButton ToNative(ThumbnailButton button, bool hidden)
    {
        var native = new ThumbButton
        {
            Mask = TaskbarNative.MaskIcon | TaskbarNative.MaskTooltip | TaskbarNative.MaskFlags,
            Id = ThumbnailCommand.ShellId(button.Id),
            Icon = TaskbarIcons.Create(button.Icon),
            // Buttons stay up after a click, so the flags omit THBF_DISMISSONCLICK.
            Flags = hidden
                ? TaskbarNative.FlagHidden
                : button.Enabled ? 0 : TaskbarNative.FlagDisabled
        };
        native.WriteTip(button.Tooltip);
        return native;
    }

    private static ThumbnailButton[] Copy(IReadOnlyList<ThumbnailButton> buttons)
    {
        var copy = new ThumbnailButton[buttons.Count];
        for (var index = 0; index < buttons.Count; index++)
            copy[index] = buttons[index];
        return copy;
    }

    private static nint CopyButtons(ReadOnlySpan<ThumbButton> buttons)
    {
        var size = Unsafe.SizeOf<ThumbButton>();
        var memory = Marshal.AllocHGlobal(size * buttons.Length);
        for (var index = 0; index < buttons.Length; index++)
        {
            var button = buttons[index];
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref button, 1));
            Marshal.Copy(bytes.ToArray(), 0, memory + (index * size), bytes.Length);
        }

        return memory;
    }

    private sealed class TaskbarConnection : IDisposable
    {
        // IUnknown is 0 QueryInterface, 1 AddRef, 2 Release.
        // ITaskbarList is 3 HrInit, 4 AddTab, 5 DeleteTab, 6 ActivateTab, 7 SetActiveAlt.
        // ITaskbarList2 is 8 MarkFullscreenWindow.
        // ITaskbarList3 is 9 SetProgressValue, 10 SetProgressState, 11 RegisterTab, 12 UnregisterTab,
        // 13 SetTabOrder, 14 SetTabActive, 15 ThumbBarAddButtons, 16 ThumbBarUpdateButtons.
        private const int SlotHrInit = 3;
        private const int SlotAddButtons = 15;
        private const int SlotUpdateButtons = 16;

        private readonly TaskbarRcw _rcw;
        private nint _pointer;
        private int _disposed;

        private TaskbarConnection(nint pointer, TaskbarRcw rcw)
        {
            _pointer = pointer;
            _rcw = rcw;
        }

        public static TaskbarConnection? TryCreate()
        {
            if (!OperatingSystem.IsWindows())
                return null;

            var hr = TaskbarNative.CoCreateInstance(
                in TaskbarNative.ClsidTaskbarList,
                0,
                TaskbarNative.InprocServer,
                in TaskbarNative.IidTaskbarList3,
                out var pointer);
            if (hr < 0 || pointer == 0)
                return null;

            try
            {
                var rcw = (TaskbarRcw)TaskbarComWrappers.Shared.GetOrCreateObjectForComInstance(
                    pointer,
                    CreateObjectFlags.UniqueInstance);
                return new TaskbarConnection(pointer, rcw);
            }
            catch (Exception)
            {
                Marshal.Release(pointer);
                return null;
            }
        }

        public int HrInit() => Invoke(SlotHrInit);

        public int AddButtons(nint hwnd, uint count, nint buttons) => InvokeButtons(SlotAddButtons, hwnd, count, buttons);

        public int UpdateButtons(nint hwnd, uint count, nint buttons) => InvokeButtons(SlotUpdateButtons, hwnd, count, buttons);

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            // CreateObject added a reference, and CoCreateInstance's reference is still held.
            _rcw.Release();
            var pointer = Interlocked.Exchange(ref _pointer, IntPtr.Zero);
            if (pointer != 0)
                Marshal.Release(pointer);
        }

        private int Invoke(int slot)
        {
            var method = ReadSlot(slot);
            var call = Marshal.GetDelegateForFunctionPointer<InitCall>(method);
            return call(_pointer);
        }

        private int InvokeButtons(int slot, nint hwnd, uint count, nint buttons)
        {
            var method = ReadSlot(slot);
            var call = Marshal.GetDelegateForFunctionPointer<ButtonsCall>(method);
            return call(_pointer, hwnd, count, buttons);
        }

        private nint ReadSlot(int slot)
        {
            var table = Marshal.ReadIntPtr(_pointer);
            return Marshal.ReadIntPtr(table, slot * IntPtr.Size);
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int InitCall(nint self);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int ButtonsCall(nint self, nint hwnd, uint count, nint buttons);
    }

    private sealed class TaskbarComWrappers : ComWrappers
    {
        public static readonly TaskbarComWrappers Shared = new();

        private TaskbarComWrappers()
        {
        }

        protected override unsafe ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count)
        {
            count = 0;
            return null;
        }

        protected override object CreateObject(nint externalComObject, CreateObjectFlags flags) =>
            new TaskbarRcw(externalComObject);

        protected override void ReleaseObjects(IEnumerable objects)
        {
            foreach (var obj in objects)
            {
                if (obj is TaskbarRcw rcw)
                    rcw.Release();
            }
        }
    }

    private sealed class TaskbarRcw
    {
        private nint _pointer;

        public TaskbarRcw(nint pointer)
        {
            Marshal.AddRef(pointer);
            _pointer = pointer;
        }

        public void Release()
        {
            var pointer = Interlocked.Exchange(ref _pointer, IntPtr.Zero);
            if (pointer != 0)
                Marshal.Release(pointer);
        }
    }
}
