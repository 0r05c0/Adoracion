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

namespace Adoracion.App.Services;

/// <summary>
/// Turns an unhandled exception into the details line and the full trace the error dialog shows.
/// </summary>
public sealed class UnhandledErrorReport
{
    /// <summary>
    /// Builds the report for <paramref name="exception"/>.
    /// </summary>
    /// <param name="exception">The unhandled exception.</param>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is null.</exception>
    public UnhandledErrorReport(Exception exception)
    {
        Exception = exception ?? throw new ArgumentNullException(nameof(exception));
        Details = exception.GetType().FullName + ": " + exception.Message;
        Trace = exception.ToString();
    }

    /// <summary>
    /// Gets the exception this report describes.
    /// </summary>
    public Exception Exception { get; }

    /// <summary>
    /// Gets the exception type and message.
    /// </summary>
    public string Details { get; }

    /// <summary>
    /// Gets the full exception text, including the stack and any inner exception.
    /// </summary>
    public string Trace { get; }

    /// <summary>
    /// Builds a report from an <see cref="AppDomain.UnhandledException"/> payload.
    /// A payload that is not an exception becomes an exception whose message is that payload.
    /// </summary>
    /// <param name="exceptionObject">The object stored on the unhandled-exception event.</param>
    /// <returns>The report for that payload.</returns>
    public static UnhandledErrorReport FromObject(object? exceptionObject)
    {
        if (exceptionObject is Exception exception)
            return new UnhandledErrorReport(exception);

        var text = exceptionObject?.ToString();
        if (string.IsNullOrWhiteSpace(text))
            text = "Unknown error";

        return new UnhandledErrorReport(new Exception(text));
    }
}
