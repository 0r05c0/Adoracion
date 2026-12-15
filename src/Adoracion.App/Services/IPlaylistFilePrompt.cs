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

using System.Threading.Tasks;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Services;

/// <summary>
/// Shows the save or open playlist dialog. The view model prepares the mode before this call.
/// </summary>
public interface IPlaylistFilePrompt
{
    /// <summary>
    /// Shows <paramref name="files"/> and waits until the operator accepts or dismisses it.
    /// </summary>
    /// <param name="files">The dialog already set to save or open.</param>
    /// <returns>True when the operator accepts.</returns>
    Task<bool> ShowAsync(PlaylistFileViewModel files);
}
