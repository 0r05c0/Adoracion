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
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Adoracion.App.Services;

namespace Adoracion.App.Views;

/// <summary>
/// Confirm, alert, and error window. Closing it returns dismiss.
/// </summary>
public partial class DialogWindow : Window
{
    private readonly Button _accept;
    private readonly Button _cancel;
    private readonly TextBlock _message;

    /// <summary>
    /// Creates the dialog and wires the buttons.
    /// </summary>
    public DialogWindow()
    {
        InitializeComponent();
        _accept = this.FindControl<Button>("AcceptButton")
            ?? throw new InvalidOperationException("The dialog is missing its OK button.");
        _cancel = this.FindControl<Button>("CancelButton")
            ?? throw new InvalidOperationException("The dialog is missing its cancel button.");
        _message = this.FindControl<TextBlock>("MessageText")
            ?? throw new InvalidOperationException("The dialog is missing its message.");
        _accept.Click += OnAccept;
        _cancel.Click += OnCancel;
    }

    /// <summary>
    /// Sets the title, message, and whether cancel is shown.
    /// </summary>
    /// <param name="title">The window title.</param>
    /// <param name="message">The body.</param>
    /// <param name="showCancel">True for a confirm question.</param>
    public void Configure(string title, string message, bool showCancel)
    {
        Title = title;
        _message.Text = message;
        _cancel.IsVisible = showCancel;
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnAccept(object? sender, RoutedEventArgs e) => Close(DialogOutcome.Accept);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(DialogOutcome.Cancel);
}
