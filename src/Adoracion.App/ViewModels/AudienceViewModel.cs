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
/// </summary>
public partial class AudienceViewModel : ObservableObject
{
    private readonly IUiScheduler _scheduler;
    private string? _pendingImage;
    private int _directShow;

    /// <summary>
    /// Creates the audience state. Without a playback port it changes only through <see cref="Show"/>.
    /// </summary>
    /// <param name="playback">The playback port. The audience follows whatever it starts or stops.</param>
    /// <param name="scheduler">Moves port events onto the UI thread. Tests omit it and run inline.</param>
    public AudienceViewModel(IPlaybackService? playback = null, IUiScheduler? scheduler = null)
    {
        _scheduler = scheduler ?? new ImmediateScheduler();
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
    /// Gets a value indicating whether the last image could not be found.
    /// </summary>
    public bool IsMissing { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the image control should be visible.
    /// </summary>
    public bool IsImageVisible => Phase is AudiencePhase.ImageShowing or AudiencePhase.ImageFading;

    /// <summary>
    /// Gets the still the operator miniature paints. It is the image the audience is showing.
    /// </summary>
    public string? MiniaturePath =>
        IsImageVisible && !string.IsNullOrWhiteSpace(ImagePath) ? ImagePath : null;

    /// <summary>
    /// Gets a value indicating whether the video surface should be visible.
    /// </summary>
    public bool IsVideoVisible => Phase == AudiencePhase.VideoPlaying;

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
    /// Occurs when playback starts, so a closed audience window can come back.
    /// </summary>
    public event EventHandler? ShowRequested;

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
            ImagePath = path;
            SetPhase(AudiencePhase.ImageShowing);
            return;
        }

        if (type == MediaType.Video)
        {
            IsMissing = false;
            ImagePath = null;
            _pendingImage = null;
            SetPhase(AudiencePhase.VideoPlaying);
            return;
        }

        if (type == MediaType.Audio)
            ReleaseToIdle();
    }

    private void ReleaseToIdle()
    {
        ImagePath = null;
        _pendingImage = null;
        if (Phase != AudiencePhase.Idle)
        {
            SetPhase(AudiencePhase.Idle);
            return;
        }

        OnPropertyChanged(nameof(ImagePath));
        OnPropertyChanged(nameof(IsImageVisible));
        OnPropertyChanged(nameof(MiniaturePath));
    }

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
        if (Phase != AudiencePhase.VideoPlaying)
            return;

        SetPhase(AudiencePhase.Idle);
    }

    private void SetPhase(AudiencePhase phase)
    {
        Phase = phase;
        OnPropertyChanged(nameof(Phase));
        OnPropertyChanged(nameof(ImagePath));
        OnPropertyChanged(nameof(IsMissing));
        OnPropertyChanged(nameof(IsImageVisible));
        OnPropertyChanged(nameof(MiniaturePath));
        OnPropertyChanged(nameof(IsVideoVisible));
    }
}
