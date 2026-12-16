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
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Audience window state. It does not reference a media engine.
/// With a clock, a still or a video fades in from idle, fades back to idle, and dissolves into the next picture.
/// </summary>
public partial class AudienceViewModel : ObservableObject
{
    /// <summary>
    /// Gets how many steps a full fade takes. The app ticks every 20 milliseconds, so a full fade is about 400 milliseconds.
    /// </summary>
    public const int FadeSteps = 20;

    private readonly IUiScheduler _scheduler;
    private readonly IPlaybackClock? _visuals;
    private string? _pendingImage;
    private int _directShow;
    private int _fadeToken;
    private double _imageOpacity;
    private double _videoOpacity;
    private double _incomingOpacity;
    private double _holdOpacity;
    private bool _holdArmed;

    /// <summary>
    /// Creates the audience state. Without a playback port it changes only through <see cref="Show"/>.
    /// </summary>
    /// <param name="playback">The playback port. The audience follows whatever it starts or stops.</param>
    /// <param name="scheduler">Moves port events onto the UI thread. Tests omit it and run inline.</param>
    /// <param name="visuals">Ticks the picture fade. When omitted, a picture appears and disappears at once.</param>
    public AudienceViewModel(IPlaybackService? playback = null, IUiScheduler? scheduler = null, IPlaybackClock? visuals = null)
    {
        _scheduler = scheduler ?? new ImmediateScheduler();
        _visuals = visuals;
        if (playback is not null)
            playback.NowPlayingChanged += OnNowPlayingChanged;
    }

    /// <summary>
    /// Gets the current phase.
    /// </summary>
    public AudiencePhase Phase { get; private set; } = AudiencePhase.Idle;

    /// <summary>
    /// Gets the image path while an image is showing.
    /// </summary>
    public string? ImagePath { get; private set; }

    /// <summary>
    /// Gets the still fading in over <see cref="ImagePath"/>.
    /// </summary>
    public string? IncomingImagePath { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the last image could not be found.
    /// </summary>
    public bool IsMissing { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the image control should be visible.
    /// </summary>
    public bool IsImageVisible =>
        Phase is AudiencePhase.ImageShowing or AudiencePhase.ImageFading || ImageOpacity > 0.001;

    /// <summary>
    /// Gets a value indicating whether <see cref="IncomingImagePath"/> should be visible.
    /// </summary>
    public bool IsIncomingVisible => !string.IsNullOrWhiteSpace(IncomingImagePath);

    /// <summary>
    /// Gets the still the operator miniature paints. It is the image the audience is showing.
    /// </summary>
    public string? MiniaturePath =>
        IsImageVisible && !string.IsNullOrWhiteSpace(ImagePath) ? ImagePath : null;

    /// <summary>
    /// Gets a value indicating whether the video surface should be visible.
    /// </summary>
    public bool IsVideoVisible => Phase == AudiencePhase.VideoPlaying || VideoOpacity > 0.001;

    /// <summary>
    /// Gets how opaque the current still is, from 0 to 1.
    /// </summary>
    public double ImageOpacity => _imageOpacity;

    /// <summary>
    /// Gets how opaque the video is, from 0 to 1.
    /// </summary>
    public double VideoOpacity => _videoOpacity;

    /// <summary>
    /// Gets how opaque the incoming still is, from 0 to 1.
    /// </summary>
    public double IncomingOpacity => _incomingOpacity;

    /// <summary>
    /// Gets how opaque the held video frame is, from 0 to 1.
    /// </summary>
    public double HoldOpacity => _holdOpacity;

    /// <summary>
    /// Gets a value indicating whether the held video frame should be visible.
    /// </summary>
    public bool IsHoldVisible => HoldOpacity > 0.001;

    /// <summary>
    /// Gets whether a picture fully covers the idle wallpaper and the welcome text.
    /// </summary>
    public bool CoversIdle =>
        HoldOpacity >= 0.999 || IncomingOpacity >= 0.999 || ImageOpacity >= 0.999 || VideoOpacity >= 0.999;

    /// <summary>
    /// Occurs on the operator thread immediately before the engine opens the next video,
    /// so the audience window can keep the frame that is already on screen.
    /// </summary>
    public event EventHandler? OutgoingHoldRequested;

    /// <summary>
    /// Occurs when playback starts, so a closed audience window can come back.
    /// </summary>
    public event EventHandler? ShowRequested;

    /// <summary>
    /// Shows an image or a video from <paramref name="path"/>. Audio clears a still.
    /// </summary>
    /// <param name="path">The media path.</param>
    public void Show(string? path)
    {
        // A direct show is newer than a playback notice already waiting on the UI thread.
        _directShow++;
        ApplyShow(path);
    }

    /// <summary>
    /// Drops the still or the video and returns the audience window to idle.
    /// </summary>
    public void ClearPresentation()
    {
        _directShow++;
        ReleaseToIdle();
    }

    /// <summary>
    /// Asks the audience window to keep the current video frame and cover the next video with it.
    /// Call this on the operator thread, immediately before the engine opens that video.
    /// A window that keeps no frame leaves the fade to run on the surface itself.
    /// </summary>
    public void CaptureOutgoingVideo()
    {
        if (_visuals is null || VideoOpacity <= 0.001)
            return;

        _holdArmed = false;
        OutgoingHoldRequested?.Invoke(this, EventArgs.Empty);
        if (!_holdArmed)
            return;

        SetHoldOpacity(1);
    }

    /// <summary>
    /// Remembers that the audience window kept the outgoing video frame.
    /// </summary>
    public void ArmHold() => _holdArmed = true;

    /// <summary>
    /// Starts a fade toward <paramref name="nextImage"/>.
    /// </summary>
    /// <param name="nextImage">The image that will show when the fade completes.</param>
    public void BeginFade(string nextImage)
    {
        _pendingImage = nextImage;
        SetPhase(AudiencePhase.ImageFading);
    }

    /// <summary>
    /// Finishes the fade on the pending image.
    /// </summary>
    public void CompleteFade()
    {
        if (!string.IsNullOrWhiteSpace(_pendingImage) && File.Exists(_pendingImage))
        {
            ImagePath = _pendingImage;
            IsMissing = false;
            SetPhase(AudiencePhase.ImageShowing);
        }
        else
        {
            SetPhase(string.IsNullOrWhiteSpace(ImagePath) ? AudiencePhase.Idle : AudiencePhase.ImageShowing);
        }

        _pendingImage = null;
    }

    /// <summary>
    /// Leaves video playback and returns to idle.
    /// </summary>
    public void StopVideo()
    {
        if (Phase != AudiencePhase.VideoPlaying && VideoOpacity <= 0.001 && HoldOpacity <= 0.001)
            return;

        ReleaseToIdle();
    }

    private void OnNowPlayingChanged(object? sender, string? path)
    {
        var seen = _directShow;
        _scheduler.Post(() =>
        {
            if (seen != _directShow)
                return;

            if (path is null)
            {
                ReleaseToIdle();
                return;
            }

            ApplyShow(path);
            ShowRequested?.Invoke(this, EventArgs.Empty);
        });
    }

    private void ApplyShow(string? path)
    {
        var type = MediaClassifier.DetermineMediaType(path);
        if (type == MediaType.Image)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                IsMissing = true;
                ImagePath = null;
                SetPhase(AudiencePhase.Idle);
                return;
            }

            IsMissing = false;
            if (_visuals is null)
            {
                ImagePath = path;
                SetPhase(AudiencePhase.ImageShowing);
                return;
            }

            FadeToImage(path);
            return;
        }

        if (type == MediaType.Video)
        {
            IsMissing = false;
            if (_visuals is null)
            {
                ImagePath = null;
                _pendingImage = null;
                SetPhase(AudiencePhase.VideoPlaying);
                return;
            }

            FadeToVideo();
            return;
        }

        if (type == MediaType.Audio)
            ReleaseToIdle();
    }

    private void ReleaseToIdle()
    {
        if (_visuals is null || !HasPixels)
        {
            ImagePath = null;
            _pendingImage = null;
            if (Phase != AudiencePhase.Idle)
            {
                SetPhase(AudiencePhase.Idle);
                return;
            }

            Notify();
            return;
        }

        FadeToIdle();
    }

    private bool HasPixels =>
        ImageOpacity > 0.001 || VideoOpacity > 0.001 || IncomingOpacity > 0.001 || HoldOpacity > 0.001;

    private void FadeToImage(string path)
    {
        CancelVisuals();
        if (IncomingOpacity >= ImageOpacity && !string.IsNullOrWhiteSpace(IncomingImagePath))
        {
            ImagePath = IncomingImagePath;
            SetImageOpacity(Math.Max(ImageOpacity, IncomingOpacity));
        }

        ClearIncoming();

        // The outgoing video stays fully opaque and the still dissolves over it. Idle stays covered.
        if (VideoOpacity > 0.001 || HoldOpacity > 0.001 || Phase == AudiencePhase.VideoPlaying)
        {
            SetVideoOpacity(1);
            ImagePath = path;
            SetImageOpacity(0);
            Enter(AudiencePhase.ImageShowing);
            StartRamp(0, 1, SetImageOpacity, () =>
            {
                SetImageOpacity(1);
                SetVideoOpacity(0);
                SetHoldOpacity(0);
                _holdArmed = false;
                Enter(AudiencePhase.ImageShowing);
            });
            return;
        }

        if (ImageOpacity > 0.001
            && !string.IsNullOrWhiteSpace(ImagePath)
            && !string.Equals(ImagePath, path, StringComparison.Ordinal))
        {
            // The outgoing still stays fully opaque, so the idle wallpaper does not show between the two items.
            SetImageOpacity(1);
            IncomingImagePath = path;
            OnPropertyChanged(nameof(IncomingImagePath));
            OnPropertyChanged(nameof(IsIncomingVisible));
            SetIncomingOpacity(0);
            Enter(AudiencePhase.ImageFading);
            StartRamp(0, 1, SetIncomingOpacity, () =>
            {
                ImagePath = path;
                OnPropertyChanged(nameof(ImagePath));
                OnPropertyChanged(nameof(MiniaturePath));
                SetImageOpacity(1);
                ClearIncoming();
                Enter(AudiencePhase.ImageShowing);
            });
            return;
        }

        ImagePath = path;
        OnPropertyChanged(nameof(ImagePath));
        OnPropertyChanged(nameof(MiniaturePath));
        Enter(AudiencePhase.ImageShowing);
        if (ImageOpacity >= 0.999)
            return;

        StartRamp(ImageOpacity, 1, SetImageOpacity, () =>
        {
            SetImageOpacity(1);
            Enter(AudiencePhase.ImageShowing);
        });
    }

    private void FadeToVideo()
    {
        CancelVisuals();
        // The window copied the outgoing frame before the engine opened this file. Fade that copy off the new video.
        if (HoldOpacity > 0.001)
        {
            SetVideoOpacity(1);
            Enter(AudiencePhase.VideoPlaying);
            FadeOverlays(keepVideo: true, () =>
            {
                ClearStill();
                SetHoldOpacity(0);
                _holdArmed = false;
                Enter(AudiencePhase.VideoPlaying);
            });
            return;
        }

        if (ImageOpacity > 0.001 || IncomingOpacity > 0.001
            || Phase is AudiencePhase.ImageShowing or AudiencePhase.ImageFading)
        {
            // The next video is already opaque under the still, so the fade reveals that video and not the idle wallpaper.
            SetVideoOpacity(1);
            Enter(AudiencePhase.VideoPlaying);
            FadeOverlays(keepVideo: true, () =>
            {
                ClearStill();
                Enter(AudiencePhase.VideoPlaying);
            });
            return;
        }

        if (Phase == AudiencePhase.VideoPlaying || VideoOpacity > 0.001)
        {
            // No copied frame is available. Stay opaque so next and previous do not open the idle wallpaper.
            SetVideoOpacity(1);
            Enter(AudiencePhase.VideoPlaying);
            return;
        }

        ClearStill();
        Enter(AudiencePhase.VideoPlaying);
        if (VideoOpacity >= 0.999)
            return;

        StartRamp(VideoOpacity, 1, SetVideoOpacity, () =>
        {
            SetVideoOpacity(1);
            Enter(AudiencePhase.VideoPlaying);
        });
    }

    private void FadeToIdle()
    {
        CancelVisuals();
        FadeOverlays(keepVideo: false, () =>
        {
            ImagePath = null;
            _pendingImage = null;
            SetPhase(AudiencePhase.Idle);
        });
    }

    private void FadeOverlays(bool keepVideo, Action done)
    {
        var imageFrom = ImageOpacity;
        var incomingFrom = IncomingOpacity;
        var holdFrom = HoldOpacity;
        var videoFrom = VideoOpacity;
        if (imageFrom <= 0.001 && incomingFrom <= 0.001 && holdFrom <= 0.001 && (keepVideo || videoFrom <= 0.001))
        {
            done();
            return;
        }

        StartRamp(0, 1, progress =>
        {
            var keep = 1 - progress;
            SetImageOpacity(imageFrom * keep);
            SetIncomingOpacity(incomingFrom * keep);
            SetHoldOpacity(holdFrom * keep);
            if (!keepVideo)
                SetVideoOpacity(videoFrom * keep);
        }, done);
    }

    private void CancelVisuals()
    {
        _fadeToken++;
        _visuals?.Stop();
    }

    private void StartRamp(double from, double to, Action<double> apply, Action finish)
    {
        _visuals?.Stop();
        var token = ++_fadeToken;
        if (Math.Abs(to - from) < 0.001)
        {
            apply(to);
            finish();
            return;
        }

        var steps = Math.Max(1, (int)Math.Round(Math.Abs(to - from) * FadeSteps));
        var step = 0;
        _visuals!.Start(() =>
        {
            if (token != _fadeToken)
                return;

            step++;
            var progress = Math.Clamp(step / (double)steps, 0, 1);
            apply(from + ((to - from) * progress));
            if (step < steps)
                return;

            _visuals.Stop();
            if (token == _fadeToken)
                finish();
        });
    }

    private void ClearStill()
    {
        if (ImagePath is null && IncomingImagePath is null && ImageOpacity <= 0.001 && IncomingOpacity <= 0.001)
            return;

        ImagePath = null;
        _pendingImage = null;
        SetImageOpacity(0);
        ClearIncoming();
        OnPropertyChanged(nameof(ImagePath));
        OnPropertyChanged(nameof(MiniaturePath));
    }

    private void ClearIncoming()
    {
        if (IncomingImagePath is null && IncomingOpacity <= 0.001)
            return;

        IncomingImagePath = null;
        SetIncomingOpacity(0);
        OnPropertyChanged(nameof(IncomingImagePath));
        OnPropertyChanged(nameof(IsIncomingVisible));
    }

    private void SetImageOpacity(double value) => SetOpacity(ref _imageOpacity, value, nameof(ImageOpacity), nameof(IsImageVisible));

    private void SetVideoOpacity(double value) => SetOpacity(ref _videoOpacity, value, nameof(VideoOpacity), nameof(IsVideoVisible));

    private void SetIncomingOpacity(double value) => SetOpacity(ref _incomingOpacity, value, nameof(IncomingOpacity), null);

    private void SetHoldOpacity(double value) => SetOpacity(ref _holdOpacity, value, nameof(HoldOpacity), nameof(IsHoldVisible));

    private void SetOpacity(ref double field, double value, string opacityName, string? visibilityName)
    {
        value = Math.Clamp(value, 0, 1);
        if (Math.Abs(field - value) < 0.0001)
            return;

        var wasCovered = CoversIdle;
        var wasVisible = visibilityName is null ? false : visibilityName switch
        {
            nameof(IsImageVisible) => IsImageVisible,
            nameof(IsVideoVisible) => IsVideoVisible,
            nameof(IsHoldVisible) => IsHoldVisible,
            _ => false
        };
        field = value;
        OnPropertyChanged(opacityName);
        if (visibilityName is not null && wasVisible != (visibilityName switch
        {
            nameof(IsImageVisible) => IsImageVisible,
            nameof(IsVideoVisible) => IsVideoVisible,
            nameof(IsHoldVisible) => IsHoldVisible,
            _ => false
        }))
        {
            OnPropertyChanged(visibilityName);
            if (visibilityName == nameof(IsImageVisible))
                OnPropertyChanged(nameof(MiniaturePath));
        }

        if (wasCovered != CoversIdle)
            OnPropertyChanged(nameof(CoversIdle));
    }

    private void Enter(AudiencePhase phase)
    {
        Phase = phase;
        Notify();
    }

    private void SetPhase(AudiencePhase phase)
    {
        _fadeToken++;
        _visuals?.Stop();
        Phase = phase;
        _imageOpacity = Phase is AudiencePhase.ImageShowing or AudiencePhase.ImageFading ? 1 : 0;
        _videoOpacity = Phase == AudiencePhase.VideoPlaying ? 1 : 0;
        _incomingOpacity = 0;
        IncomingImagePath = null;
        _holdOpacity = 0;
        _holdArmed = false;
        Notify();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(Phase));
        OnPropertyChanged(nameof(ImagePath));
        OnPropertyChanged(nameof(IncomingImagePath));
        OnPropertyChanged(nameof(IsMissing));
        OnPropertyChanged(nameof(IsImageVisible));
        OnPropertyChanged(nameof(IsIncomingVisible));
        OnPropertyChanged(nameof(IsVideoVisible));
        OnPropertyChanged(nameof(IsHoldVisible));
        OnPropertyChanged(nameof(MiniaturePath));
        OnPropertyChanged(nameof(ImageOpacity));
        OnPropertyChanged(nameof(VideoOpacity));
        OnPropertyChanged(nameof(IncomingOpacity));
        OnPropertyChanged(nameof(HoldOpacity));
        OnPropertyChanged(nameof(CoversIdle));
    }
}
