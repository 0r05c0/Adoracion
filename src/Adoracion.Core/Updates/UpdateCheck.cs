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
using System.Threading.Tasks;

namespace Adoracion.Core.Updates;

/// <summary>
/// Compares the running version with the latest stable release. It does not download or install.
/// </summary>
public sealed class UpdateCheck
{
    private readonly IReleaseSource _source;

    /// <summary>
    /// Creates a check that reads releases from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">The release port. Tests pass a fake.</param>
    public UpdateCheck(IReleaseSource source)
    {
        _source = source;
    }

    /// <summary>
    /// Compares <paramref name="local"/> with the latest release. A source that throws becomes no update.
    /// Flatpak and Linux never set <see cref="UpdateReport.CanApply"/>.
    /// </summary>
    /// <param name="local">The version of the running build.</param>
    /// <param name="channel">Where the check is running.</param>
    /// <returns>Whether a newer tag exists, and whether Windows may install it.</returns>
    public async Task<UpdateReport> CheckAsync(Version local, UpdateChannel channel)
    {
        AppRelease release;
        try
        {
            release = await _source.GetLatestAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A failed request is the same answer v1 gave: no update, and the app stays open.
            return UpdateReport.None;
        }

        var newer = ReleaseVersion.IsNewer(release.Tag, local);
        var canApply = newer && channel == UpdateChannel.Windows && release.WindowsPackage is not null;
        return new UpdateReport(newer, canApply, release.Tag, release.WindowsPackage);
    }
}
