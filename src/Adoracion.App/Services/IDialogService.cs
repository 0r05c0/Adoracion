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

namespace Adoracion.App.Services;

/// <summary>
/// Confirm, alert, and error messages. View models ask this port. The window is an adapter.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Asks the operator to accept or cancel.
    /// </summary>
    /// <param name="message">The question.</param>
    /// <param name="title">The window title.</param>
    /// <returns>Accept, cancel, or dismiss when the window is closed.</returns>
    Task<DialogOutcome> ConfirmAsync(string message, string title);

    /// <summary>
    /// Shows a notice with one button.
    /// </summary>
    /// <param name="message">The notice.</param>
    /// <param name="title">The window title.</param>
    /// <returns>Accept, or dismiss when the window is closed.</returns>
    Task<DialogOutcome> AlertAsync(string message, string title);

    /// <summary>
    /// Shows an error with one button.
    /// </summary>
    /// <param name="message">The error.</param>
    /// <param name="title">The window title.</param>
    /// <returns>Accept, or dismiss when the window is closed.</returns>
    Task<DialogOutcome> ShowErrorAsync(string message, string title);
}
