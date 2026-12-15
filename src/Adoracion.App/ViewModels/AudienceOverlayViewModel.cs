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
using CommunityToolkit.Mvvm.Input;
using Adoracion.Core.Input;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Scheduling;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Scripture text, the idle background, and the controls that appear over the audience window.
/// </summary>
public partial class AudienceOverlayViewModel : ObservableObject
{
    private readonly IPlaybackService _playback;
    private readonly IUiScheduler _scheduler;
    private readonly AudienceAppearance _appearance;
    private readonly Action? _playPause;
    private int _generation;

    /// <summary>
    /// Creates the overlay.
    /// </summary>
    /// <param name="playback">The transport the play button and audience keys call.</param>
    /// <param name="appearance">The saved appearance.</param>
    /// <param name="scheduler">Posts the hide action. Tests pass a scheduler they run by hand.</param>
    /// <param name="fileExists">Checks the background file. Tests pass a fake.</param>
    /// <param name="playPause">Runs the operator play and pause, including a crossfade. Tests omit it.</param>
    public AudienceOverlayViewModel(
        IPlaybackService playback,
        AudienceAppearance appearance,
        IUiScheduler scheduler,
        Func<string, bool>? fileExists = null,
        Action? playPause = null)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _playPause = playPause;
        var exists = fileExists ?? File.Exists;
        ShowBackground = appearance.BackgroundEnabled
            && !string.IsNullOrWhiteSpace(appearance.BackgroundPath)
            && exists(appearance.BackgroundPath);
    }

    /// <summary>
    /// Gets the overlay text.
    /// </summary>
    public string Text => _appearance.Text;

    /// <summary>
    /// Gets the text position.
    /// </summary>
    public string Position => _appearance.Position;

    /// <summary>
    /// Gets the font size.
    /// </summary>
    public double FontSize => _appearance.FontSize;

    /// <summary>
    /// Gets a value indicating whether the idle background image should show.
    /// </summary>
    public bool ShowBackground { get; }

    /// <summary>
    /// Gets the idle background path when the image is enabled and the file exists.
    /// </summary>
    public string? BackgroundPath => ShowBackground ? _appearance.BackgroundPath : null;

    /// <summary>
    /// Gets a value indicating whether the overlay controls are visible.
    /// </summary>
    public bool ControlsVisible { get; private set; }

    /// <summary>
    /// Shows the controls and asks the scheduler to hide them after the timeout.
    /// </summary>
    public void MouseMove()
    {
        ControlsVisible = true;
        OnPropertyChanged(nameof(ControlsVisible));
        var generation = ++_generation;
        _scheduler.Post(() =>
        {
            if (generation != _generation)
                return;

            ControlsVisible = false;
            OnPropertyChanged(nameof(ControlsVisible));
        });
    }

    /// <summary>
    /// Occurs when the operator asks to close the audience window.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Asks the audience window to close. The view model has no window reference.
    /// </summary>
    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Plays or pauses through the transport.
    /// </summary>
    [RelayCommand]
    private void PlayPause()
    {
        if (_playPause is not null)
            _playPause();
        else
            _playback.TogglePlayPause();
    }

    /// <summary>
    /// Runs an audience-window hotkey.
    /// </summary>
    /// <param name="key">The key the operator pressed.</param>
    /// <param name="modifiers">The modifiers held with the key.</param>
    public void Press(OperatorKey key, OperatorModifiers modifiers)
    {
        var match = HotkeyMap.Find(key, modifiers);
        if (match?.Action == OperatorAction.PlayPause)
            PlayPause();
    }
}
