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

namespace Adoracion.Core.Shell;

/// <summary>
/// Identifies one button on the taskbar thumbnail toolbar.
/// </summary>
public enum ThumbnailButtonId
{
    /// <summary>Gets the previous-row button.</summary>
    Previous,

    /// <summary>Gets the play and pause button.</summary>
    PlayPause,

    /// <summary>Gets the stop button.</summary>
    Stop,

    /// <summary>Gets the next-row button.</summary>
    Next
}

/// <summary>
/// Identifies the picture drawn on a thumbnail button. A skin does not supply these pictures.
/// </summary>
public enum ThumbnailIconKind
{
    /// <summary>Gets the previous picture.</summary>
    Previous,

    /// <summary>Gets the play picture.</summary>
    Play,

    /// <summary>Gets the pause picture.</summary>
    Pause,

    /// <summary>Gets the stop picture.</summary>
    Stop,

    /// <summary>Gets the next picture.</summary>
    Next
}

/// <summary>
/// One button the thumbnail toolbar should show.
/// </summary>
public sealed class ThumbnailButton
{
    /// <summary>
    /// Creates a button.
    /// </summary>
    /// <param name="id">Which transport action the button runs.</param>
    /// <param name="tooltip">The text the shell shows for the button.</param>
    /// <param name="icon">The picture drawn on the button.</param>
    /// <param name="enabled">True when the operator can click the button.</param>
    public ThumbnailButton(ThumbnailButtonId id, string tooltip, ThumbnailIconKind icon, bool enabled)
    {
        Id = id;
        Tooltip = tooltip ?? string.Empty;
        Icon = icon;
        Enabled = enabled;
    }

    /// <summary>Gets which transport action the button runs.</summary>
    public ThumbnailButtonId Id { get; }

    /// <summary>Gets the text the shell shows for the button.</summary>
    public string Tooltip { get; }

    /// <summary>Gets the picture drawn on the button.</summary>
    public ThumbnailIconKind Icon { get; }

    /// <summary>Gets whether the operator can click the button.</summary>
    public bool Enabled { get; }
}
