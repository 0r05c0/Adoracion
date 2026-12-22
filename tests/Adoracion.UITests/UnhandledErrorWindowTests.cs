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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Adoracion.App.Services;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// Opens the unhandled-error dialog without a desktop session.
/// </summary>
public class UnhandledErrorWindowTests
{
    /// <summary>
    /// The trace starts hidden. Show trace reveals it, Hide trace hides it, and OK closes the window.
    /// </summary>
    [AvaloniaFact]
    public void Trace_starts_hidden_and_ok_closes()
    {
        Exception error;
        try
        {
            throw new InvalidOperationException("projector lost");
        }
        catch (Exception ex)
        {
            error = ex;
        }

        var dialog = new UnhandledErrorWindow();
        dialog.Configure(new UnhandledErrorReport(error), UnhandledErrorLabels.English);
        dialog.Show();

        var details = dialog.FindControl<TextBlock>("DetailsText");
        var trace = dialog.FindControl<TextBox>("TraceText");
        var traceButton = dialog.FindControl<Button>("TraceButton");
        var accept = dialog.FindControl<Button>("AcceptButton");
        Assert.NotNull(details);
        Assert.NotNull(trace);
        Assert.NotNull(traceButton);
        Assert.NotNull(accept);
        Assert.Contains("projector lost", details.Text);
        Assert.False(trace.IsVisible);
        Assert.Equal("Show trace", traceButton.Content);
        Assert.Equal("OK", accept.Content);
        Assert.True(accept.IsDefault);

        traceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(trace.IsVisible);
        Assert.Contains("projector lost", trace.Text);
        Assert.Equal("Hide trace", traceButton.Content);

        traceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(trace.IsVisible);
        Assert.Equal("Show trace", traceButton.Content);

        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(closed);
    }
}
