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

using SharpGen.Runtime;
using SharpGen.Runtime.Win32;
using Vortice.MediaFoundation;

namespace Adoracion.Infrastructure.Engines;

/// <summary>
/// Plays the first audio stream of a file through a Media Foundation media session and the default audio renderer.
/// The session owns the audio clock, so <see cref="PositionMs"/> is what the listener is hearing.
/// </summary>
internal sealed class MediaFoundationAudio : IDisposable
{
    private const int NoWait = 1;
    private const uint TopologyReady = 100;
    private const int NoEventsAvailable = unchecked((int)0xC00D3E80);
    private static readonly Guid TopologyStatusKey = new("30c5018d-9a53-454b-ad9e-6d5f8fa7c43b");
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PauseTimeout = TimeSpan.FromSeconds(1);

    // A quarter-second in 100-nanosecond units. Early enough that a sample is not dropped as late, and short enough that the meter does not drain the item.
    private const ulong MeterLead = 250UL * 10_000;

    private readonly object _gate = new();
    private readonly IMFMediaSource _source;
    private readonly IMFMediaSession _session;
    private readonly LevelGrabber? _meter;
    private IMFPresentationClock? _clock;
    private IMFSimpleAudioVolume? _volumeControl;
    private int _wantedVolume = 100;
    private int _appliedVolume = -1;
    private bool _disposed;

    private MediaFoundationAudio(IMFMediaSource source, IMFMediaSession session, LevelGrabber? meter)
    {
        _source = source;
        _session = session;
        _meter = meter;
    }

    /// <summary>
    /// Occurs with levels from the tap in front of the renderer, or with an empty list when that tap pauses or stops.
    /// </summary>
    public event Action<double[]>? LevelsMeasured
    {
        add
        {
            if (_meter is not null)
                _meter.Measured += value;
        }
        remove
        {
            if (_meter is not null)
                _meter.Measured -= value;
        }
    }

    /// <summary>
    /// Gets whether the session was started and has not ended or failed.
    /// </summary>
    public bool Running { get; private set; }

    /// <summary>
    /// Gets whether the session reported that it is paused.
    /// </summary>
    public bool Paused { get; private set; }

    /// <summary>
    /// Occurs with a message when the audio session fails after it opened.
    /// </summary>
    public event EventHandler<string>? Failed;

    /// <summary>
    /// Gets whether the audio reached its end.
    /// </summary>
    public bool Ended { get; private set; }

    /// <summary>
    /// Gets the last session error, or null.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Gets the position the audio renderer has reached, in milliseconds.
    /// </summary>
    public long PositionMs
    {
        get
        {
            lock (_gate)
            {
                if (_disposed)
                    return 0;

                try
                {
                    _clock ??= _session.Clock?.QueryInterface<IMFPresentationClock>();
                    return _clock is null ? 0 : _clock.Time / 10_000;
                }
                catch (Exception)
                {
                    return 0;
                }
            }
        }
    }

    /// <summary>
    /// Opens the first audio stream of <paramref name="path"/> and waits until the topology is ready.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="error">Why audio could not be opened, or null when the file simply has no audio.</param>
    /// <returns>The audio, or null when there is none to play.</returns>
    public static MediaFoundationAudio? TryOpen(string path, out string? error) =>
        TryOpen(path, MediaFactory.MFCreateAudioRendererActivate, out error);

    /// <summary>
    /// Opens the first audio stream of <paramref name="path"/> and sends it to the renderer that <paramref name="renderer"/> creates.
    /// The default is the audio device. A test passes a renderer that needs no device.
    /// </summary>
    /// <param name="path">The media file.</param>
    /// <param name="renderer">Creates the renderer activation object.</param>
    /// <param name="error">Why audio could not be opened, or null when the file simply has no audio.</param>
    /// <returns>The audio, or null when there is none to play.</returns>
    internal static MediaFoundationAudio? TryOpen(string path, Func<IMFActivate> renderer, out string? error)
    {
        var opened = Open(path, renderer, withMeter: true, out error);
        if (opened is not null || error is null)
            return opened;

        // A failed tap must not replace the renderer. Open the same file again with the renderer alone.
        return Open(path, renderer, withMeter: false, out error);
    }

    private static MediaFoundationAudio? Open(string path, Func<IMFActivate> renderer, bool withMeter, out string? error)
    {
        error = null;
        IMFMediaSource? source = null;
        IMFMediaSession? session = null;
        LevelGrabber? meter = null;
        try
        {
            using var resolver = MediaFactory.MFCreateSourceResolver();
            source = resolver.CreateObjectFromURL(path, SourceResolverFlags.MediaSource | SourceResolverFlags.Read, null!);
            using var descriptor = source.CreatePresentationDescriptor();
            if (!SelectFirstAudio(descriptor, out var audioStream))
            {
                source.Shutdown();
                source.Dispose();
                return null;
            }

            if (withMeter)
                meter = new LevelGrabber();

            using (audioStream)
            {
                using var topology = BuildTopology(source, descriptor, audioStream!, renderer, meter);
                session = MediaFactory.MFCreateMediaSession(null!);
                session.SetTopology(SessionSetTopologyFlags.None, topology);
            }

            var audio = new MediaFoundationAudio(source, session, meter);
            meter = null;
            source = null;
            session = null;
            if (!audio.WaitUntilReady(out error))
            {
                audio.Dispose();
                return null;
            }

            return audio;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            meter?.Dispose();
            session?.Dispose();
            if (source is not null)
            {
                try
                {
                    source.Shutdown();
                }
                catch (Exception)
                {
                }

                source.Dispose();
            }

            return null;
        }
    }

    /// <summary>
    /// Starts playing from <paramref name="positionMs"/>.
    /// </summary>
    /// <param name="positionMs">The start position in milliseconds.</param>
    public void Start(long positionMs)
    {
        var position = new Variant { Type = VariantType.Default, ElementType = VariantElementType.Long, Value = positionMs * 10_000 };
        if (!Invoke("Start", () => _session.Start(null, position)))
            return;

        Paused = false;
        Ended = false;
        Running = true;
    }

    /// <summary>
    /// Moves to <paramref name="positionMs"/> and keeps playing.
    /// </summary>
    /// <param name="positionMs">The new position in milliseconds.</param>
    public void Seek(long positionMs) => Start(positionMs);

    /// <summary>
    /// Freezes the audio and its clock.
    /// </summary>
    public void Pause() => Invoke("Pause", () => _session.Pause());

    /// <summary>
    /// Continues from the paused position. The session takes commands one at a time, so this waits briefly for it to report the pause first.
    /// </summary>
    public void Resume()
    {
        var deadline = DateTime.UtcNow + PauseTimeout;
        while (!Paused && !Ended && DateTime.UtcNow < deadline)
        {
            Update();
            if (!Paused)
                Thread.Sleep(5);
        }

        // An empty variant continues from the paused position. A null pointer is rejected.
        if (Invoke("Resume", () => _session.Start(null, new Variant())))
            Paused = false;
    }

    /// <summary>
    /// Sets the volume. The renderer takes it as soon as its volume service exists.
    /// </summary>
    /// <param name="volume">The volume from 0 to 100.</param>
    public void SetVolume(int volume)
    {
        _wantedVolume = Math.Clamp(volume, 0, 100);
        ApplyVolume();
    }

    /// <summary>
    /// Reads pending session events without waiting.
    /// </summary>
    public void Update()
    {
        while (TryReadEvent(out var type, out var status, out var detail))
        {
            if (status.Failure && type != MediaEventTypes.SessionClosed)
            {
                Fail("Audio session " + type + " failed: 0x" + status.Code.ToString("X8") + ".");
                Ended = true;
            }
            else if (type == MediaEventTypes.SessionPaused)
            {
                Paused = true;
            }
            else if (type == MediaEventTypes.SessionStarted)
            {
                Paused = false;
            }
            else if (type == MediaEventTypes.SessionEnded)
            {
                Ended = true;
                Running = false;
            }
            else if (type == MediaEventTypes.SessionTopologyStatus && detail == TopologyReady)
            {
                ApplyVolume();
            }
        }
    }

    /// <summary>
    /// Closes the session and releases the source.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
        }

        Running = false;
        try
        {
            _session.Close();
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
            while (DateTime.UtcNow < deadline)
            {
                if (!TryReadEvent(out var type, out _, out _))
                {
                    Thread.Sleep(10);
                    continue;
                }

                if (type == MediaEventTypes.SessionClosed)
                    break;
            }
        }
        catch (Exception)
        {
        }

        try
        {
            _source.Shutdown();
        }
        catch (Exception)
        {
        }

        try
        {
            _session.Shutdown();
        }
        catch (Exception)
        {
        }

        _volumeControl?.Dispose();
        _clock?.Dispose();
        _session.Dispose();
        _source.Dispose();
        _meter?.Dispose();
    }

    private static bool SelectFirstAudio(IMFPresentationDescriptor descriptor, out IMFStreamDescriptor? audioStream)
    {
        audioStream = null;
        for (var index = 0; index < descriptor.StreamDescriptorCount; index++)
        {
            descriptor.GetStreamDescriptorByIndex(index, out _, out var stream);
            if (audioStream is null && stream.MediaTypeHandler.MajorType == MediaTypeGuids.Audio)
            {
                descriptor.SelectStream(index);
                audioStream = stream;
            }
            else
            {
                descriptor.DeselectStream(index);
                stream.Dispose();
            }
        }

        return audioStream is not null;
    }

    private static IMFTopology BuildTopology(IMFMediaSource source, IMFPresentationDescriptor descriptor, IMFStreamDescriptor audioStream, Func<IMFActivate> createRenderer, LevelGrabber? meter)
    {
        var topology = MediaFactory.MFCreateTopology();
        using var sourceNode = MediaFactory.MFCreateTopologyNode(TopologyType.SourcestreamNode);
        sourceNode.Set(TopologyNodeAttributeKeys.Source, source);
        sourceNode.Set(TopologyNodeAttributeKeys.PresentationDescriptor, descriptor);
        sourceNode.Set(TopologyNodeAttributeKeys.StreamDescriptor, audioStream);

        using var outputNode = MediaFactory.MFCreateTopologyNode(TopologyType.OutputNode);
        using var renderer = createRenderer();
        outputNode.SetObject(renderer);
        outputNode.Set(TopologyNodeAttributeKeys.NoshutdownOnRemove, false);

        topology.AddNode(sourceNode);
        topology.AddNode(outputNode);
        if (meter is null)
        {
            sourceNode.ConnectOutput(0, outputNode, 0);
            return topology;
        }

        // Output 0 is the renderer. The pipeline waits for it. Output 1 only listens, and may be dropped when it falls behind.
        using var tee = MediaFactory.MFCreateTopologyNode(TopologyType.TeeNode);
        tee.Set(TopologyNodeAttributeKeys.Primaryoutput, 0u);
        tee.SetBlob(TopologyNodeAttributeKeys.Discardable, BitConverter.GetBytes(1u));
        using var meterType = LevelGrabber.CreateMediaType();
        using var activate = MediaFactory.MFCreateSampleGrabberSinkActivate(meterType, meter);
        // IgnoreClock marks the sink rateless. A rateless branch beside the renderer receives only the preroll, about one second, and then the bars freeze until the next item.
        // The lead presents each sample a quarter-second early, so the clock does not drop it as late, and the sink stays on the clock for the whole item.
        activate.Set(SampleGrabberSinkAttributeKeys.SampleTimeOffset, MeterLead);
        using var meterNode = MediaFactory.MFCreateTopologyNode(TopologyType.OutputNode);
        meterNode.SetObject(activate);
        meterNode.Set(TopologyNodeAttributeKeys.NoshutdownOnRemove, false);
        topology.AddNode(tee);
        topology.AddNode(meterNode);
        sourceNode.ConnectOutput(0, tee, 0);
        tee.ConnectOutput(0, outputNode, 0);
        tee.ConnectOutput(1, meterNode, 0);
        return topology;
    }

    private bool WaitUntilReady(out string? error)
    {
        error = null;
        var deadline = DateTime.UtcNow + OpenTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (!TryReadEvent(out var type, out var status, out var detail))
            {
                Thread.Sleep(10);
                continue;
            }

            if (status.Failure)
            {
                error = "Audio session " + type + " failed: 0x" + status.Code.ToString("X8") + ".";
                return false;
            }

            if (type == MediaEventTypes.SessionTopologyStatus && detail == TopologyReady)
            {
                ApplyVolume();
                return true;
            }
        }

        error = "The audio renderer did not become ready in " + OpenTimeout.TotalSeconds + " seconds.";
        return false;
    }

    private bool TryReadEvent(out MediaEventTypes type, out Result status, out uint detail)
    {
        type = MediaEventTypes.Unknown;
        status = Result.Ok;
        detail = 0;
        try
        {
            using var mediaEvent = _session.GetEvent(NoWait);
            type = mediaEvent.EventType;
            status = mediaEvent.Status;
            if (type == MediaEventTypes.SessionTopologyStatus && mediaEvent.GetUInt32(TopologyStatusKey, out var value).Success)
                detail = value;

            return true;
        }
        catch (SharpGenException exception) when (exception.ResultCode.Code == NoEventsAvailable)
        {
            return false;
        }
    }

    private void ApplyVolume()
    {
        lock (_gate)
        {
            if (_disposed || _wantedVolume == _appliedVolume)
                return;

            try
            {
                using var services = _session.QueryInterface<IMFGetService>();
                _volumeControl ??= services.GetService<IMFSimpleAudioVolume>(MediaServiceKeys.PolicyVolume);
                _volumeControl.MasterVolume = _wantedVolume / 100f;
                _appliedVolume = _wantedVolume;
            }
            catch (Exception)
            {
                // The volume service only exists after the topology is ready. Update() tries again.
            }
        }
    }

    private bool Invoke(string operation, Action action)
    {
        string? failure = null;
        lock (_gate)
        {
            if (_disposed)
                return false;

            try
            {
                action();
                return true;
            }
            catch (Exception exception)
            {
                failure = "Audio " + operation + " failed: " + exception.Message;
            }
        }

        Fail(failure);
        return false;
    }

    private void Fail(string message)
    {
        Error ??= message;
        Running = false;
        Failed?.Invoke(this, message);
    }
}
