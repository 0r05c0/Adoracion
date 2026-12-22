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
using Adoracion.Core.Interfaces;

namespace Adoracion.Core.Tests;

/// <summary>
/// Formats an unhandled exception and shows one dialog at a time.
/// </summary>
public class UnhandledErrorReportTests
{
    /// <summary>
    /// Details are the type and the message. The trace keeps the stack and the inner exception.
    /// </summary>
    [Fact]
    public void Details_and_trace_come_from_the_exception()
    {
        Exception inner;
        try
        {
            throw new InvalidOperationException("disk full");
        }
        catch (Exception ex)
        {
            inner = ex;
        }

        Exception outer;
        try
        {
            throw new InvalidOperationException("save failed", inner);
        }
        catch (Exception ex)
        {
            outer = ex;
        }

        var report = new UnhandledErrorReport(outer);

        Assert.Contains(typeof(InvalidOperationException).FullName!, report.Details);
        Assert.Contains("save failed", report.Details);
        Assert.DoesNotContain("disk full", report.Details);
        Assert.Contains("save failed", report.Trace);
        Assert.Contains("disk full", report.Trace);
        Assert.Contains(nameof(Details_and_trace_come_from_the_exception), report.Trace);
    }

    /// <summary>
    /// A missing exception is refused.
    /// </summary>
    [Fact]
    public void Null_exception_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => new UnhandledErrorReport(null!));
    }

    /// <summary>
    /// One error opens the dialog once. A second error while it is open is not shown again.
    /// </summary>
    [Fact]
    public void Second_error_while_the_dialog_is_open_is_not_shown()
    {
        var log = new FakeLog();
        var shown = 0;
        UnhandledErrorReporter? reporter = null;
        reporter = new UnhandledErrorReporter(
            log,
            show: (_, _) =>
            {
                shown++;
                reporter!.ReportUi(new InvalidOperationException("second"));
            },
            invokeOnUi: work => work());

        reporter.ReportUi(new InvalidOperationException("first"));

        Assert.Equal(1, shown);
        Assert.Contains(log.Lines, line => line.Contains("Unhandled UI exception", StringComparison.Ordinal) && line.Contains("first", StringComparison.Ordinal));
        Assert.Contains(log.Lines, line => line.Contains("Unhandled UI exception", StringComparison.Ordinal) && line.Contains("second", StringComparison.Ordinal));
    }

    private sealed class FakeLog : ILoggingService
    {
        public List<string> Lines { get; } = new();

        public void Log(string message) => Lines.Add(message);
    }
}
