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

using System.Runtime.InteropServices;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Plays signed 16-bit PCM that a LibVLC audio callback copied. The callback replaces LibVLC's own output, so the samples have to be written here or the speakers stay silent.
/// </summary>
internal sealed class PcmSpeaker : IDisposable
{
    private const int Slots = 4;
    private const uint WaveMapper = 0xFFFFFFFF;
    private const uint HeaderDone = 1;
    private const int PulsePlayback = 1;

    /// <summary>Gets the wave format tag for 16-bit integer PCM.</summary>
    internal const ushort PcmFormatTag = 1;

    /// <summary>Gets the PulseAudio format for signed 16-bit little-endian PCM.</summary>
    internal const int PulseSigned16Le = 3;
    private static readonly int WaveFlagsOffset = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));

    private readonly object _gate = new();
    private IntPtr _pulse;
    private IntPtr _wave;
    private readonly Slot[] _slots = new Slot[Slots];
    private bool _disposed;

    private PcmSpeaker(IntPtr pulse, IntPtr wave)
    {
        _pulse = pulse;
        _wave = wave;
    }

    /// <summary>
    /// Opens the default speakers for <paramref name="sampleRate"/> and <paramref name="channels"/>.
    /// </summary>
    /// <param name="sampleRate">The rate LibVLC was asked to deliver.</param>
    /// <param name="channels">The channel count.</param>
    /// <param name="speaker">The open speaker, or null.</param>
    /// <returns>True when a later write will reach the speakers.</returns>
    public static bool TryOpen(int sampleRate, int channels, out PcmSpeaker? speaker)
    {
        speaker = null;
        if (sampleRate < 1000 || channels < 1)
            return false;

        if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libpulse-simple.so.0", out _))
        {
            var spec = new PaSampleSpec
            {
                Format = PulseSigned16Le,
                Rate = (uint)sampleRate,
                Channels = (byte)Math.Min(channels, 8)
            };
            var handle = pa_simple_new(IntPtr.Zero, "Adoracion", PulsePlayback, IntPtr.Zero, "Playback", ref spec, IntPtr.Zero, IntPtr.Zero, out _);
            if (handle == IntPtr.Zero)
                return false;

            speaker = new PcmSpeaker(handle, IntPtr.Zero);
            return true;
        }

        if (OperatingSystem.IsWindows() && NativeLibrary.TryLoad("winmm.dll", out _))
        {
            var format = new WaveFormatEx
            {
                FormatTag = PcmFormatTag,
                Channels = (ushort)channels,
                SamplesPerSecond = (uint)sampleRate,
                BitsPerSample = 16,
                BlockAlign = (ushort)(channels * 2),
                Size = 0
            };
            format.AvgBytesPerSecond = format.SamplesPerSecond * format.BlockAlign;
            if (waveOutOpen(out var handle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0 || handle == IntPtr.Zero)
                return false;

            speaker = new PcmSpeaker(IntPtr.Zero, handle);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gets whether the wave header is the 48-byte layout whose done flag sits at byte 24.
    /// The driver sets that flag when a block finishes. Reading another field leaves the queue full and later blocks are dropped.
    /// </summary>
    internal static bool WaveHeaderMatchesDriver() =>
        Marshal.SizeOf<WaveHeader>() == 48 && WaveFlagsOffset == 24;

    /// <summary>
    /// Writes <paramref name="interleaved"/> to the speakers. The buffer is already scaled for the volume.
    /// </summary>
    /// <param name="interleaved">Signed 16-bit samples, one frame after another.</param>
    public void Write(ReadOnlySpan<short> interleaved)
    {
        if (interleaved.IsEmpty)
            return;

        var bytes = new byte[interleaved.Length * sizeof(short)];
        MemoryMarshal.Cast<short, byte>(interleaved).CopyTo(bytes);
        lock (_gate)
        {
            if (_disposed)
                return;

            if (_pulse != IntPtr.Zero)
            {
                var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                try
                {
                    pa_simple_write(_pulse, pin.AddrOfPinnedObject(), (nuint)bytes.Length, out _);
                }
                finally
                {
                    pin.Free();
                }

                return;
            }

            if (_wave == IntPtr.Zero)
                return;

            var slot = FreeSlot();
            if (slot < 0)
                return;

            WriteWave(slot, bytes);
        }
    }

    /// <summary>
    /// Closes the device.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            if (_pulse != IntPtr.Zero)
            {
                pa_simple_free(_pulse);
                _pulse = IntPtr.Zero;
            }

            if (_wave != IntPtr.Zero)
            {
                for (var index = 0; index < _slots.Length; index++)
                    ReleaseSlot(index);

                waveOutClose(_wave);
                _wave = IntPtr.Zero;
            }
        }
    }

    private int FreeSlot()
    {
        for (var index = 0; index < _slots.Length; index++)
        {
            if (_slots[index].Header == IntPtr.Zero)
                return index;

            var flags = Marshal.ReadInt32(_slots[index].Header, WaveFlagsOffset);
            if ((flags & HeaderDone) != 0)
            {
                waveOutUnprepareHeader(_wave, _slots[index].Header, (uint)Marshal.SizeOf<WaveHeader>());
                ReleaseSlot(index);
                return index;
            }
        }

        return -1;
    }

    private void WriteWave(int index, byte[] bytes)
    {
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var header = new WaveHeader
        {
            Data = pin.AddrOfPinnedObject(),
            BufferLength = (uint)bytes.Length
        };
        var native = Marshal.AllocHGlobal(Marshal.SizeOf<WaveHeader>());
        Marshal.StructureToPtr(header, native, false);
        var prepared = waveOutPrepareHeader(_wave, native, (uint)Marshal.SizeOf<WaveHeader>());
        if (prepared != 0 || waveOutWrite(_wave, native, (uint)Marshal.SizeOf<WaveHeader>()) != 0)
        {
            pin.Free();
            Marshal.FreeHGlobal(native);
            return;
        }

        _slots[index] = new Slot(pin, native, bytes);
    }

    private void ReleaseSlot(int index)
    {
        var slot = _slots[index];
        if (slot.Header != IntPtr.Zero)
            Marshal.FreeHGlobal(slot.Header);

        if (slot.Pin.IsAllocated)
            slot.Pin.Free();

        _slots[index] = default;
    }

    private readonly struct Slot
    {
        public Slot(GCHandle pin, IntPtr header, byte[] bytes)
        {
            Pin = pin;
            Header = header;
            Bytes = bytes;
        }

        public GCHandle Pin { get; }
        public IntPtr Header { get; }
        public byte[] Bytes { get; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PaSampleSpec
    {
        public int Format;
        public uint Rate;
        public byte Channels;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        public ushort FormatTag;
        public ushort Channels;
        public uint SamplesPerSecond;
        public uint AvgBytesPerSecond;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength;
        public uint BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [DllImport("libpulse-simple.so.0")]
    private static extern IntPtr pa_simple_new(
        IntPtr server,
        string name,
        int direction,
        IntPtr device,
        string streamName,
        ref PaSampleSpec spec,
        IntPtr channelMap,
        IntPtr attributes,
        out int error);

    [DllImport("libpulse-simple.so.0")]
    private static extern int pa_simple_write(IntPtr simple, IntPtr data, nuint bytes, out int error);

    [DllImport("libpulse-simple.so.0")]
    private static extern void pa_simple_free(IntPtr simple);

    [DllImport("winmm.dll")]
    private static extern uint waveOutOpen(out IntPtr handle, uint device, ref WaveFormatEx format, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    private static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr handle);
}
