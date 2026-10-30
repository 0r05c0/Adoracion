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

using Adoracion.App.Services;

namespace Adoracion.Core.Tests;

/// <summary>
/// A scripted dialog stands in for the window.
/// </summary>
public class DialogServiceTests
{
    /// <summary>
    /// Confirm can accept, cancel, or dismiss when the window is closed.
    /// </summary>
    [Fact]
    public async Task Fake_dialog_returns_accept_cancel_and_dismiss()
    {
        var dialog = new FakeDialogService();

        dialog.Next = DialogOutcome.Accept;
        Assert.Equal(DialogOutcome.Accept, await dialog.ConfirmAsync("Remove this hymn?", "Confirm"));

        dialog.Next = DialogOutcome.Cancel;
        Assert.Equal(DialogOutcome.Cancel, await dialog.ConfirmAsync("Remove this hymn?", "Confirm"));

        dialog.Next = DialogOutcome.Dismiss;
        Assert.Equal(DialogOutcome.Dismiss, await dialog.ConfirmAsync("Remove this hymn?", "Confirm"));
        Assert.Equal(DialogOutcome.Dismiss, await dialog.ShowErrorAsync("The file is missing.", "Error"));
    }

    private sealed class FakeDialogService : IDialogService
    {
        public DialogOutcome Next { get; set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(Next);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(Next);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(Next);
    }
}
