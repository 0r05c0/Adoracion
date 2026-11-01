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
using System.IO;
using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Localization;
using Adoracion.Core.Themes;

namespace Adoracion.App.Services;

/// <summary>
/// Keeps one theme override directly after the dark base theme.
/// </summary>
public sealed class AvaloniaThemeApplier : IThemeApplier
{
    private readonly ILoggingService _logger;
    private readonly IDialogService _dialogs;
    private readonly Translations? _translations;
    private IStyle? _override;

    /// <summary>
    /// Creates the applier.
    /// </summary>
    /// <param name="logger">Receives a theme that failed to load.</param>
    /// <param name="dialogs">Shows the error to the operator.</param>
    /// <param name="translations">The error prefix. A null catalog uses the Spanish fallback.</param>
    public AvaloniaThemeApplier(ILoggingService logger, IDialogService dialogs, Translations? translations = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _translations = translations;
    }

    /// <inheritdoc />
    public ThemeApplyResult Apply(ThemeChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        var app = Application.Current ?? throw new InvalidOperationException("The application is not running.");
        RemoveOverride(app);
        try
        {
            if (choice.CustomFile is not null)
                Insert(app, LoadCustom(choice.CustomFile));
            else if (choice.Mode == ThemeMode.Light)
                Insert(app, LoadBuiltInLight());

            app.RequestedThemeVariant = choice.Mode == ThemeMode.Light ? ThemeVariant.Light : ThemeVariant.Dark;
            return new ThemeApplyResult(true, null);
        }
        catch (Exception ex)
        {
            RemoveOverride(app);
            app.RequestedThemeVariant = ThemeVariant.Dark;
            var prefix = _translations?.GetString("Error_ApplyingTheme", "Error al aplicar el tema:")
                ?? "Error al aplicar el tema:";
            var name = string.IsNullOrWhiteSpace(choice.CustomFile) ? "Light" : Path.GetFileName(choice.CustomFile);
            var message = prefix + " " + name + " " + ex.Message;
            _logger.Log(message);
            _ = _dialogs.ShowErrorAsync(message, "Adoracion");
            return new ThemeApplyResult(false, ex.Message);
        }
    }

    private static IStyle LoadBuiltInLight() =>
        new StyleInclude(new Uri("avares://Adoracion.App/"))
        {
            Source = new Uri("avares://Adoracion.App/Themes/LightTheme.axaml")
        };

    private static IStyle LoadCustom(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var loaded = AvaloniaRuntimeXamlLoader.Load(
            File.ReadAllText(fullPath),
            typeof(MainWindow).Assembly,
            null,
            new Uri(fullPath),
            false);
        if (loaded is not IStyle style)
            throw new InvalidOperationException("A theme file must use a Styles root.");

        return style;
    }

    private void Insert(Application app, IStyle style)
    {
        var index = DarkIndex(app.Styles);
        app.Styles.Insert(index < 0 ? app.Styles.Count : index + 1, style);
        _override = style;
    }

    private void RemoveOverride(Application app)
    {
        if (_override is null)
            return;

        app.Styles.Remove(_override);
        _override = null;
    }

    private static int DarkIndex(Styles styles)
    {
        for (var i = 0; i < styles.Count; i++)
        {
            if (styles[i] is StyleInclude include
                && include.Source?.ToString().Contains("DarkTheme.axaml", StringComparison.Ordinal) == true)
                return i;
        }

        return -1;
    }
}
