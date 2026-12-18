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
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Services;

namespace Adoracion.Infrastructure.Settings;

/// <summary>
/// Copies the logging toggle from settings.db into the logging switch and the early JSON file, at startup and on every change.
/// </summary>
public sealed class LoggingSettingSync : IDisposable
{
    private readonly ISettingsStore _settings;
    private readonly LoggingSwitch _switch;
    private readonly UserSettingsFile _file;

    /// <summary>
    /// Applies the stored toggle now and listens for later changes.
    /// </summary>
    /// <param name="settings">The settings store that the settings page writes.</param>
    /// <param name="loggingSwitch">The switch the logger reads.</param>
    /// <param name="file">The JSON file read on the next startup before settings.db opens.</param>
    public LoggingSettingSync(ISettingsStore settings, LoggingSwitch loggingSwitch, UserSettingsFile file)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _switch = loggingSwitch ?? throw new ArgumentNullException(nameof(loggingSwitch));
        _file = file ?? throw new ArgumentNullException(nameof(file));

        var stored = ReadStored();
        _switch.SetToggle(stored);
        if (_file.ReadLogging() != stored)
            _file.WriteLogging(stored);

        _settings.SettingChanged += OnSettingChanged;
    }

    /// <summary>
    /// Stops listening for setting changes.
    /// </summary>
    public void Dispose() => _settings.SettingChanged -= OnSettingChanged;

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (e.Key != SettingKeys.Logging)
            return;

        var stored = ReadStored();
        _switch.SetToggle(stored);
        _file.WriteLogging(stored);
    }

    private bool ReadStored() =>
        string.Equals(_settings.GetSetting(SettingKeys.Logging, "false"), "true", StringComparison.OrdinalIgnoreCase);
}
