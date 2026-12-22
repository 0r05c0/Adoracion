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

using Adoracion.Core.Localization;

namespace Adoracion.App.Services;

/// <summary>
/// Button and title text for the unhandled-error dialog.
/// </summary>
public sealed class UnhandledErrorLabels
{
    /// <summary>
    /// Creates the labels shown on the dialog.
    /// </summary>
    /// <param name="title">The window title.</param>
    /// <param name="intro">The unexpected-error sentence.</param>
    /// <param name="showTrace">The button that reveals the trace.</param>
    /// <param name="hideTrace">The button that hides the trace.</param>
    /// <param name="ok">The button that closes the dialog.</param>
    public UnhandledErrorLabels(string title, string intro, string showTrace, string hideTrace, string ok)
    {
        Title = title;
        Intro = intro;
        ShowTrace = showTrace;
        HideTrace = hideTrace;
        Ok = ok;
    }

    /// <summary>
    /// Gets the window title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the unexpected-error sentence.
    /// </summary>
    public string Intro { get; }

    /// <summary>
    /// Gets the label that reveals the trace.
    /// </summary>
    public string ShowTrace { get; }

    /// <summary>
    /// Gets the label that hides the trace.
    /// </summary>
    public string HideTrace { get; }

    /// <summary>
    /// Gets the label that closes the dialog.
    /// </summary>
    public string Ok { get; }

    /// <summary>
    /// English labels used when no catalog is loaded.
    /// </summary>
    public static UnhandledErrorLabels English { get; } = new(
        "Error",
        "An unexpected error occurred.",
        "Show trace",
        "Hide trace",
        "OK");

    /// <summary>
    /// Reads the labels from <paramref name="translations"/>, or <see cref="English"/> when none is loaded.
    /// </summary>
    /// <param name="translations">The active catalog, or null before settings open.</param>
    /// <returns>The labels for the current language.</returns>
    public static UnhandledErrorLabels From(Translations? translations)
    {
        if (translations is null)
            return English;

        return new UnhandledErrorLabels(
            translations.GetString("Error_Title", English.Title),
            translations.GetString("Error_Unexpected", English.Intro),
            translations.GetString("Button_ShowTrace", English.ShowTrace),
            translations.GetString("Button_HideTrace", English.HideTrace),
            translations.GetString("Button_OK", English.Ok));
    }
}
