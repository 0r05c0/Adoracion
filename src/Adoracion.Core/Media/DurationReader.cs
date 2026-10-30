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
using System.Threading;
using System.Threading.Tasks;

namespace Adoracion.Core.Media;

/// <summary>
/// Writes a formatted duration onto a <see cref="MediaFile"/>. A failure does not escape to the caller.
/// </summary>
public sealed class DurationReader
{
    private readonly IDurationProbe _probe;

    /// <summary>
    /// Creates the reader.
    /// </summary>
    /// <param name="probe">The engine probe. Tests pass a fake.</param>
    public DurationReader(IDurationProbe probe)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
    }

    /// <summary>
    /// Fills <see cref="MediaFile.Duration"/> for audio and video. Images are left unchanged.
    /// </summary>
    /// <param name="file">The row to update.</param>
    /// <param name="cancellationToken">Cancels the probe.</param>
    /// <returns>The probe task.</returns>
    public async Task ReadAsync(MediaFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Type == MediaType.Image || MediaClassifier.DetermineMediaType(file.FilePath) == MediaType.Image)
            return;

        if (string.IsNullOrWhiteSpace(file.FilePath) || !File.Exists(file.FilePath))
        {
            file.IsMissing = true;
            return;
        }

        long? duration;
        try
        {
            duration = await _probe.TryGetDurationAsync(file.FilePath, cancellationToken);
        }
        catch (Exception)
        {
            return;
        }

        if (duration is null or < 0)
            return;

        file.Duration = Adoracion.Core.TimeText.Format(duration.Value);
        file.IsMissing = false;
    }
}
