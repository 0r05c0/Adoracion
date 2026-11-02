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

    private readonly object _gate = new();
    private readonly IMFMediaSource _source;
    private readonly IMFMediaSession _session;
    private IMFPresentationClock? _clock;
    private IMFSimpleAudioVolume? _volumeControl;
    private int _wantedVolume = 100;
    private int _appliedVolume = -1;
    private bool _disposed;

    private MediaFoundationAudio(IMFMediaSource source, IMFMediaSession session)
    {
        _source = source;
        _session = session;
    }

    /// <summary>
    /// Gets whether the session was started and has not ended or failed.
    /// </summary>
    public bool Running { get; private set; }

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
    public static MediaFoundationAudio? TryOpen(string path, out string? error)
    {
        error = null;
        IMFMediaSource? source = null;
        IMFMediaSession? session = null;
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

            using (audioStream)
            {
                using var topology = BuildTopology(source, descriptor, audioStream!);
                session = MediaFactory.MFCreateMediaSession(null!);
                session.SetTopology(SessionSetTopologyFlags.None, topology);
            }

            var audio = new MediaFoundationAudio(source, session);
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
        Invoke(() => _session.Start(null, position));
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
    public void Pause() => Invoke(() => _session.Pause());

    /// <summary>
    /// Continues from the paused position.
    /// </summary>
    public void Resume() => Invoke(() => _session.Start(null, null));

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
                Error ??= "Audio session " + type + " failed: 0x" + status.Code.ToString("X8") + ".";
                Running = false;
                Ended = true;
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

    private static IMFTopology BuildTopology(IMFMediaSource source, IMFPresentationDescriptor descriptor, IMFStreamDescriptor audioStream)
    {
        var topology = MediaFactory.MFCreateTopology();
        using var sourceNode = MediaFactory.MFCreateTopologyNode(TopologyType.SourcestreamNode);
        sourceNode.Set(TopologyNodeAttributeKeys.Source, source);
        sourceNode.Set(TopologyNodeAttributeKeys.PresentationDescriptor, descriptor);
        sourceNode.Set(TopologyNodeAttributeKeys.StreamDescriptor, audioStream);

        using var outputNode = MediaFactory.MFCreateTopologyNode(TopologyType.OutputNode);
        using var renderer = MediaFactory.MFCreateAudioRendererActivate();
        outputNode.SetObject(renderer);
        outputNode.Set(TopologyNodeAttributeKeys.NoshutdownOnRemove, false);

        topology.AddNode(sourceNode);
        topology.AddNode(outputNode);
        sourceNode.ConnectOutput(0, outputNode, 0);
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

    private void Invoke(Action action)
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            try
            {
                action();
            }
            catch (Exception exception)
            {
                Error ??= exception.Message;
            }
        }
    }
}
