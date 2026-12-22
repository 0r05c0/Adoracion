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
/// Shows an unhandled error. The trace stays hidden until the operator asks for it. OK closes the window.
/// </summary>
public partial class UnhandledErrorWindow : Window
{
    private readonly TextBlock _intro;
    private readonly TextBlock _details;
    private readonly TextBox _trace;
    private readonly Button _traceButton;
    private readonly Button _accept;
    private string _showTrace = UnhandledErrorLabels.English.ShowTrace;
    private string _hideTrace = UnhandledErrorLabels.English.HideTrace;

    /// <summary>
    /// Creates the dialog and wires the buttons.
    /// </summary>
    public UnhandledErrorWindow()
    {
        InitializeComponent();
        _intro = this.FindControl<TextBlock>("IntroText")
            ?? throw new InvalidOperationException("The error dialog is missing its intro.");
        _details = this.FindControl<TextBlock>("DetailsText")
            ?? throw new InvalidOperationException("The error dialog is missing its details.");
        _trace = this.FindControl<TextBox>("TraceText")
            ?? throw new InvalidOperationException("The error dialog is missing its trace.");
        _traceButton = this.FindControl<Button>("TraceButton")
            ?? throw new InvalidOperationException("The error dialog is missing its trace button.");
        _accept = this.FindControl<Button>("AcceptButton")
            ?? throw new InvalidOperationException("The error dialog is missing its OK button.");
        _traceButton.Click += OnToggleTrace;
        _accept.Click += OnAccept;
    }

    /// <summary>
    /// Fills the dialog with <paramref name="report"/> and <paramref name="labels"/>. The trace starts hidden.
    /// </summary>
    /// <param name="report">The details and the trace.</param>
    /// <param name="labels">The title and button text.</param>
    public void Configure(UnhandledErrorReport report, UnhandledErrorLabels labels)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(labels);

        Title = labels.Title;
        _intro.Text = labels.Intro;
        _details.Text = report.Details;
        _trace.Text = report.Trace;
        _showTrace = labels.ShowTrace;
        _hideTrace = labels.HideTrace;
        _accept.Content = labels.Ok;
        SetTraceVisible(false);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnToggleTrace(object? sender, RoutedEventArgs e) => SetTraceVisible(!_trace.IsVisible);

    private void OnAccept(object? sender, RoutedEventArgs e) => Close();

    private void SetTraceVisible(bool visible)
    {
        _trace.IsVisible = visible;
        _traceButton.Content = visible ? _hideTrace : _showTrace;
    }
}
