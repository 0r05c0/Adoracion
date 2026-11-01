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

using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Media;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Audience window state. It does not reference a media engine.
/// </summary>
public partial class AudienceViewModel : ObservableObject
{
    private string? _pendingImage;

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
    /// Gets a value indicating whether the video surface should be visible.
    /// </summary>
    public bool IsVideoVisible => Phase == AudiencePhase.VideoPlaying;

    /// <summary>
    /// Shows an image or a video from <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The media path.</param>
    public void Show(string? path)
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
            SetPhase(AudiencePhase.VideoPlaying);
        }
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
        OnPropertyChanged(nameof(IsVideoVisible));
    }
}
