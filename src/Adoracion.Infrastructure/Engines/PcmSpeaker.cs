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
/// The callback waits once <see cref="TargetLatencyMs"/> is queued. LibVLC drops a block that gets too far ahead or arrives late, and a short queue keeps the clock inside that window.
/// </summary>
internal sealed class PcmSpeaker : IDisposable
{
    private const int Slots = 32;
    private const uint WaveMapper = 0xFFFFFFFF;
    private const uint HeaderDone = 1;
    private const int PulsePlayback = 1;

    /// <summary>Gets how much audio stays queued. The callback blocks past this so playback stays continuous.</summary>
    internal const int TargetLatencyMs = 200;

    /// <summary>Gets the wave format tag for 16-bit integer PCM.</summary>
    internal const ushort PcmFormatTag = 1;

    /// <summary>Gets the PulseAudio format for signed 16-bit little-endian PCM.</summary>
    internal const int PulseSigned16Le = 3;
    private static readonly int WaveFlagsOffset = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));

    private readonly object _gate = new();
    private readonly int _sampleRate;
    private readonly int _channels;
    private IntPtr _pulse;
    private IntPtr _wave;
    private readonly Slot[] _slots = new Slot[Slots];
    private bool _disposed;
    private bool _paused;

    private PcmSpeaker(IntPtr pulse, IntPtr wave, int sampleRate, int channels)
    {
        _pulse = pulse;
        _wave = wave;
        _sampleRate = sampleRate;
        _channels = channels;
    }

    /// <summary>
    /// Gets the byte count of <paramref name="milliseconds"/> of 16-bit PCM.
    /// </summary>
    /// <param name="sampleRate">The stream rate.</param>
    /// <param name="channels">The channel count.</param>
    /// <param name="milliseconds">The duration.</param>
    /// <returns>The size in bytes.</returns>
    internal static int LatencyBytes(int sampleRate, int channels, int milliseconds)
    {
        if (sampleRate < 1 || channels < 1 || milliseconds < 1)
            return 0;

        return sampleRate * channels * sizeof(short) * milliseconds / 1000;
    }

    /// <summary>
    /// Gets whether <paramref name="incomingBytes"/> can join the queue without passing <paramref name="limit"/>.
    /// The first two blocks are always accepted, so the device still has the next block when the current one finishes.
    /// </summary>
    /// <param name="queuedBytes">Bytes already in the device.</param>
    /// <param name="queuedBlocks">Blocks already in the device.</param>
    /// <param name="incomingBytes">The next block.</param>
    /// <param name="limit">The target queue size.</param>
    /// <returns>True when the block should be written now.</returns>
    internal static bool FitsLatency(int queuedBytes, int queuedBlocks, int incomingBytes, int limit)
    {
        if (incomingBytes <= 0 || queuedBlocks < 2)
            return true;

        return queuedBytes + incomingBytes <= limit;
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
            var buffered = LatencyBytes(sampleRate, channels, TargetLatencyMs);
            var attributes = new PaBufferAttr
            {
                MaxLength = (uint)buffered * 4,
                TargetLength = (uint)buffered,
                PreBuf = (uint)buffered,
                MinReq = (uint)Math.Max(buffered / 4, channels * sizeof(short)),
                FragSize = (uint)buffered
            };
            var handle = pa_simple_new(IntPtr.Zero, "Adoracion", PulsePlayback, IntPtr.Zero, "Playback", ref spec, IntPtr.Zero, ref attributes, out _);
            if (handle == IntPtr.Zero)
                return false;

            speaker = new PcmSpeaker(handle, IntPtr.Zero, sampleRate, channels);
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

            speaker = new PcmSpeaker(IntPtr.Zero, handle, sampleRate, channels);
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
        Monitor.Enter(_gate);
        try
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

            var slot = AcquireSlot(bytes.Length);
            if (slot < 0)
                return;

            WriteWave(slot, bytes);
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    /// <summary>
    /// Holds the queued audio. Pulse discards its buffer. waveOut pauses in place.
    /// </summary>
    public void Pause()
    {
        Monitor.Enter(_gate);
        try
        {
            if (_disposed || _paused)
                return;

            _paused = true;
            if (_pulse != IntPtr.Zero)
                pa_simple_flush(_pulse, out _);

            if (_wave != IntPtr.Zero)
                waveOutPause(_wave);
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    /// <summary>
    /// Continues audio held by <see cref="Pause"/>.
    /// </summary>
    public void Resume()
    {
        Monitor.Enter(_gate);
        try
        {
            if (_disposed || !_paused)
                return;

            _paused = false;
            if (_wave != IntPtr.Zero)
                waveOutRestart(_wave);
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    /// <summary>
    /// Drops audio still queued. The next write starts at the new position.
    /// </summary>
    public void Flush()
    {
        Monitor.Enter(_gate);
        try
        {
            if (_disposed)
                return;

            if (_pulse != IntPtr.Zero)
                pa_simple_flush(_pulse, out _);

            if (_wave == IntPtr.Zero)
                return;

            waveOutReset(_wave);
            ReapDone();
            if (_paused)
                waveOutPause(_wave);
        }
        finally
        {
            Monitor.Exit(_gate);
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
                waveOutReset(_wave);
                ReapDone();
                waveOutClose(_wave);
                _wave = IntPtr.Zero;
            }
        }
    }

    private int AcquireSlot(int incomingBytes)
    {
        var limit = LatencyBytes(_sampleRate, _channels, TargetLatencyMs);
        for (var spin = 0; spin < 500; spin++)
        {
            if (_disposed || _wave == IntPtr.Zero)
                return -1;

            ReapDone();
            if (_paused || FitsLatency(QueuedBytes(), QueuedBlocks(), incomingBytes, limit))
            {
                var free = FindFreeSlot();
                if (free >= 0)
                    return free;
            }

            // The driver marks a header done on its own thread. Sleep outside the lock so close can run.
            Monitor.Exit(_gate);
            try
            {
                Thread.Sleep(4);
            }
            finally
            {
                Monitor.Enter(_gate);
            }
        }

        return -1;
    }

    private int QueuedBytes()
    {
        var total = 0;
        for (var index = 0; index < _slots.Length; index++)
        {
            if (_slots[index].Header != IntPtr.Zero)
                total += _slots[index].Bytes.Length;
        }

        return total;
    }

    private int QueuedBlocks()
    {
        var count = 0;
        for (var index = 0; index < _slots.Length; index++)
        {
            if (_slots[index].Header != IntPtr.Zero)
                count++;
        }

        return count;
    }

    private void ReapDone()
    {
        for (var index = 0; index < _slots.Length; index++)
        {
            if (_slots[index].Header == IntPtr.Zero)
                continue;

            var flags = Marshal.ReadInt32(_slots[index].Header, WaveFlagsOffset);
            if ((flags & HeaderDone) == 0)
                continue;

            waveOutUnprepareHeader(_wave, _slots[index].Header, (uint)Marshal.SizeOf<WaveHeader>());
            ReleaseSlot(index);
        }
    }

    private int FindFreeSlot()
    {
        for (var index = 0; index < _slots.Length; index++)
        {
            if (_slots[index].Header == IntPtr.Zero)
                return index;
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

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PaBufferAttr
    {
        public uint MaxLength;
        public uint TargetLength;
        public uint PreBuf;
        public uint MinReq;
        public uint FragSize;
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
        ref PaBufferAttr attributes,
        out int error);

    [DllImport("libpulse-simple.so.0")]
    private static extern int pa_simple_write(IntPtr simple, IntPtr data, nuint bytes, out int error);

    [DllImport("libpulse-simple.so.0")]
    private static extern int pa_simple_flush(IntPtr simple, out int error);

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
    private static extern uint waveOutPause(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern uint waveOutRestart(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern uint waveOutReset(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr handle);
}
