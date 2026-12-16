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
/// WinRT activation for System Media Transport Controls. The calls stay inside the Windows adapter.
/// </summary>
internal static partial class MediaControlsNative
{
    internal static readonly Guid IidInterop = new("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a");

    internal static readonly Guid IidControls = new("99fa3ff4-1742-42a6-902e-087d41f965ec");

    internal static readonly Guid IidControls2 = new("ea98d2f6-7f3c-4af2-a586-72889808efb1");

    internal static readonly Guid IidMusic2 = new("00368462-97d3-44b9-b00f-008afcefaf18");

    internal static readonly Guid IidTimeline = new("5125316a-c3a2-475b-8507-93534dc88f15");

    internal static readonly Guid IidRandomAccessStream = new("905a0fe1-bc53-11df-8c49-001e4fc686da");

    internal static readonly Guid IidStreamReference = new("857309dc-3fbf-4e7d-986f-ef3b1a07a964");

    internal static readonly Guid IidButtonHandler = new("0557e996-7b23-5bae-aa81-ea0d671143a4");

    internal static readonly Guid IidPositionHandler = new("44e34f15-bdc0-50a7-ace4-39e91fb753f1");

    internal static readonly Guid IidUnknown = new("00000000-0000-0000-C000-000000000046");

    internal static readonly Guid IidAgile = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

    internal const int MaxArtBytes = 1024 * 1024;

    [LibraryImport("combase")]
    internal static partial int RoGetActivationFactory(nint activatableClassId, in Guid iid, out nint factory);

    [LibraryImport("combase")]
    internal static partial int RoActivateInstance(nint activatableClassId, out nint instance);

    [LibraryImport("combase", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string sourceString, uint length, out nint hstring);

    [LibraryImport("combase")]
    private static partial int WindowsDeleteString(nint hstring);

    [LibraryImport("shlwapi")]
    private static unsafe partial nint SHCreateMemStream(byte* initial, uint length);

    [LibraryImport("shcore")]
    private static partial int CreateRandomAccessStreamOverStream(nint stream, uint options, in Guid iid, out nint result);

    /// <summary>
    /// Creates an HSTRING. The caller deletes it.
    /// </summary>
    /// <param name="value">The text. An empty string is allowed.</param>
    /// <returns>The handle, or zero when creation fails.</returns>
    internal static nint CreateString(string value)
    {
        var hr = WindowsCreateString(value, (uint)value.Length, out var handle);
        return hr < 0 ? 0 : handle;
    }

    /// <summary>
    /// Deletes an HSTRING. Zero is ignored.
    /// </summary>
    /// <param name="handle">The handle from <see cref="CreateString"/>.</param>
    internal static void DeleteString(nint handle)
    {
        if (handle != 0)
            WindowsDeleteString(handle);
    }

    /// <summary>
    /// Releases a COM pointer. Zero is ignored.
    /// </summary>
    /// <param name="com">The interface pointer.</param>
    internal static void Release(nint com)
    {
        if (com == 0)
            return;

        var call = Read<ReleaseCall>(com, 2);
        call(com);
    }

    /// <summary>
    /// Queries <paramref name="com"/> for <paramref name="iid"/>.
    /// </summary>
    /// <param name="com">The interface pointer.</param>
    /// <param name="iid">The requested interface.</param>
    /// <returns>The new pointer, or zero when the object does not support it.</returns>
    internal static nint Query(nint com, in Guid iid)
    {
        if (com == 0)
            return 0;

        var call = Read<QueryCall>(com, 0);
        var hr = call(com, in iid, out var result);
        return hr < 0 ? 0 : result;
    }

    /// <summary>
    /// Asks the activation factory for the controls of <paramref name="hwnd"/>.
    /// </summary>
    /// <param name="interop">The interop factory.</param>
    /// <param name="hwnd">A top-level window of this process.</param>
    /// <param name="iid">The controls interface.</param>
    /// <param name="control">The controls pointer.</param>
    /// <returns>The HRESULT.</returns>
    internal static int GetForWindow(nint interop, nint hwnd, in Guid iid, out nint control)
    {
        var call = Read<WindowCall>(interop, 6);
        return call(interop, hwnd, in iid, out control);
    }

    /// <summary>
    /// Builds a stream reference for PNG or JPEG bytes. A failure returns zero.
    /// </summary>
    /// <param name="bytes">The image bytes. The caller already limited the length.</param>
    /// <returns>An <c>IRandomAccessStreamReference</c>, or zero.</returns>
    internal static unsafe nint StreamReference(byte[] bytes)
    {
        nint stream;
        fixed (byte* pin = bytes)
            stream = SHCreateMemStream(pin, (uint)bytes.Length);

        if (stream == 0)
            return 0;

        nint random = 0;
        nint className = 0;
        nint factory = 0;
        try
        {
            if (CreateRandomAccessStreamOverStream(stream, 0, in IidRandomAccessStream, out random) < 0 || random == 0)
                return 0;

            className = CreateString("Windows.Storage.Streams.RandomAccessStreamReference");
            if (className == 0)
                return 0;

            if (RoGetActivationFactory(className, in IidStreamReference, out factory) < 0 || factory == 0)
                return 0;

            // IInspectable is six slots. CreateFromFile, CreateFromUri, then CreateFromStream.
            var call = Read<StreamCall>(factory, 8);
            if (call(factory, random, out var reference) < 0)
                return 0;

            return reference;
        }
        finally
        {
            Release(factory);
            DeleteString(className);
            Release(random);
            Release(stream);
        }
    }

    private static T Read<T>(nint com, int slot) where T : Delegate
    {
        var table = Marshal.ReadIntPtr(com);
        var method = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint ReleaseCall(nint self);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int QueryCall(nint self, in Guid iid, out nint result);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int WindowCall(nint self, nint hwnd, in Guid iid, out nint control);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int StreamCall(nint self, nint stream, out nint reference);
}
