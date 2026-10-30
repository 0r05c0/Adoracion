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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Adoracion.App.Views;

namespace Adoracion.App.Services;

/// <summary>
/// Shows <see cref="DialogWindow"/> on the desktop lifetime. A closed window is a dismiss.
/// </summary>
public sealed class AvaloniaDialogService : IDialogService
{
    /// <inheritdoc />
    public Task<DialogOutcome> ConfirmAsync(string message, string title) =>
        ShowAsync(message, title, showCancel: true);

    /// <inheritdoc />
    public Task<DialogOutcome> AlertAsync(string message, string title) =>
        ShowAsync(message, title, showCancel: false);

    /// <inheritdoc />
    public Task<DialogOutcome> ShowErrorAsync(string message, string title) =>
        ShowAsync(message, title, showCancel: false);

    private static async Task<DialogOutcome> ShowAsync(string message, string title, bool showCancel)
    {
        var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null)
            return DialogOutcome.Dismiss;

        var dialog = new DialogWindow();
        dialog.Configure(title, message, showCancel);
        try
        {
            return await dialog.ShowDialog<DialogOutcome>(owner);
        }
        catch (Exception)
        {
            return DialogOutcome.Dismiss;
        }
    }
}
