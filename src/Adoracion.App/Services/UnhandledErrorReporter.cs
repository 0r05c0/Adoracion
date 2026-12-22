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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Localization;

namespace Adoracion.App.Services;

/// <summary>
/// Logs an unhandled error and shows one dialog with the details and a hidden trace.
/// A second error while that dialog is open is logged and does not open another dialog.
/// </summary>
public sealed class UnhandledErrorReporter
{
    private readonly ILoggingService _log;
    private readonly Action<UnhandledErrorReport, UnhandledErrorLabels> _show;
    private readonly Action<Action> _invokeOnUi;
    private Func<Translations?> _translations;
    private int _showing;

    /// <summary>
    /// Creates a reporter that writes to <paramref name="log"/> and shows <see cref="UnhandledErrorWindow"/>.
    /// </summary>
    /// <param name="log">The logger that already records startup.</param>
    /// <param name="translations">The catalog used for the dialog labels. Null uses English.</param>
    /// <param name="show">Shows one dialog. Tests pass a fake. Null opens the Avalonia window.</param>
    /// <param name="invokeOnUi">Runs the dialog on the UI thread. Tests pass a fake. Null uses the Avalonia dispatcher.</param>
    public UnhandledErrorReporter(
        ILoggingService log,
        Func<Translations?>? translations = null,
        Action<UnhandledErrorReport, UnhandledErrorLabels>? show = null,
        Action<Action>? invokeOnUi = null)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _translations = translations ?? (() => null);
        _show = show ?? ShowWindow;
        _invokeOnUi = invokeOnUi ?? InvokeOnUiThread;
    }

    /// <summary>
    /// Gets or sets the reporter that <see cref="Program"/> started, so <see cref="App"/> can attach translations.
    /// </summary>
    public static UnhandledErrorReporter? Shared { get; set; }

    /// <summary>
    /// Uses <paramref name="translations"/> for later dialogs.
    /// </summary>
    /// <param name="translations">The catalog loaded with settings.</param>
    public void UseTranslations(Func<Translations?> translations)
    {
        _translations = translations ?? throw new ArgumentNullException(nameof(translations));
    }

    /// <summary>
    /// Logs a UI-thread exception and shows the dialog.
    /// </summary>
    /// <param name="exception">The unhandled UI exception.</param>
    public void ReportUi(Exception exception)
    {
        _log.Log("Unhandled UI exception: " + exception);
        Show(exception);
    }

    /// <summary>
    /// Logs an <see cref="AppDomain"/> unhandled exception and shows the dialog when the UI can open it.
    /// </summary>
    /// <param name="exceptionObject">The payload from the unhandled-exception event.</param>
    public void ReportDomain(object? exceptionObject)
    {
        _log.Log("Unhandled exception: " + exceptionObject);
        Show(UnhandledErrorReport.FromObject(exceptionObject).Exception);
    }

    /// <summary>
    /// Logs a startup failure and shows the dialog when Avalonia can still open a window.
    /// </summary>
    /// <param name="exception">The exception that left <c>Main</c>.</param>
    public void ReportStartup(Exception exception)
    {
        _log.Log("Startup failed: " + exception);
        Show(exception);
    }

    private void Show(Exception? exception)
    {
        if (exception is null)
            return;

        if (Interlocked.CompareExchange(ref _showing, 1, 0) != 0)
            return;

        try
        {
            var report = new UnhandledErrorReport(exception);
            var labels = UnhandledErrorLabels.From(_translations());
            _invokeOnUi(() => _show(report, labels));
        }
        catch (Exception ex)
        {
            _log.Log("Failed to show unhandled error dialog: " + ex);
        }
        finally
        {
            Interlocked.Exchange(ref _showing, 0);
        }
    }

    private static void InvokeOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Invoke(action);
    }

    private static void ShowWindow(UnhandledErrorReport report, UnhandledErrorLabels labels)
    {
        var dialog = new UnhandledErrorWindow();
        dialog.Configure(report, labels);
        var owner = ActiveWindow();
        if (owner is not null)
        {
            Wait(dialog.ShowDialog(owner));
            return;
        }

        var closed = new TaskCompletionSource();
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.Show();
        Wait(closed.Task);
    }

    private static Window? ActiveWindow()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return null;

        return desktop.Windows.LastOrDefault(window => window.IsActive) ?? desktop.MainWindow;
    }

    private static void Wait(Task task)
    {
        if (task.IsCompleted)
        {
            task.GetAwaiter().GetResult();
            return;
        }

        // ShowDialog returns before the operator clicks OK. A nested frame keeps the handler here until the window closes.
        var frame = new DispatcherFrame();
        task.ContinueWith(
            _ => Dispatcher.UIThread.Post(() => frame.Continue = false),
            TaskScheduler.Default);
        Dispatcher.UIThread.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }
}
