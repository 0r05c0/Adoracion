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
using System.Collections.Generic;
using System.IO;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Services;
using Adoracion.Infrastructure.Settings;
using Xunit;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Copies the settings.db logging toggle into the switch and a temp UserSettings.json.
/// </summary>
public sealed class LoggingSettingSyncTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "adoracion-logsync-" + Guid.NewGuid().ToString("N"));

    private UserSettingsFile File => new(Path.Combine(_root, UserSettingsFile.FileName));

    [Fact]
    public void Startup_CopiesStoredToggleToSwitchAndFile()
    {
        var settings = new MemorySettings();
        settings.SetSetting(SettingKeys.Logging, "true");
        var loggingSwitch = new LoggingSwitch(false);

        using var sync = new LoggingSettingSync(settings, loggingSwitch, File);

        Assert.True(loggingSwitch.IsEnabled);
        Assert.True(File.ReadLogging());
    }

    [Fact]
    public void Startup_StoredOff_TurnsOffSwitchReadFromFile()
    {
        File.WriteLogging(true);
        var loggingSwitch = new LoggingSwitch(true);

        using var sync = new LoggingSettingSync(new MemorySettings(), loggingSwitch, File);

        Assert.False(loggingSwitch.IsEnabled);
        Assert.False(File.ReadLogging());
    }

    [Fact]
    public void ToggleChange_UpdatesSwitchAndFile()
    {
        var settings = new MemorySettings();
        var loggingSwitch = new LoggingSwitch(false);
        using var sync = new LoggingSettingSync(settings, loggingSwitch, File);

        settings.SetSetting(SettingKeys.Logging, "true");
        Assert.True(loggingSwitch.IsEnabled);
        Assert.True(File.ReadLogging());

        settings.SetSetting(SettingKeys.Logging, "false");
        Assert.False(loggingSwitch.IsEnabled);
        Assert.False(File.ReadLogging());
    }

    [Fact]
    public void OtherKeyChange_LeavesSwitchAlone()
    {
        var settings = new MemorySettings();
        var loggingSwitch = new LoggingSwitch(false);
        using var sync = new LoggingSettingSync(settings, loggingSwitch, File);

        settings.SetSetting(SettingKeys.Crossfade, "true");

        Assert.False(loggingSwitch.IsEnabled);
    }

    [Fact]
    public void ForcedSwitch_StaysOnWhenToggleIsOff()
    {
        var settings = new MemorySettings();
        var loggingSwitch = new LoggingSwitch(false, forced: true);
        using var sync = new LoggingSettingSync(settings, loggingSwitch, File);

        settings.SetSetting(SettingKeys.Logging, "false");

        Assert.True(loggingSwitch.IsEnabled);
        Assert.False(File.ReadLogging());
    }

    [Fact]
    public void Dispose_StopsListening()
    {
        var settings = new MemorySettings();
        var loggingSwitch = new LoggingSwitch(false);
        var sync = new LoggingSettingSync(settings, loggingSwitch, File);

        sync.Dispose();
        settings.SetSetting(SettingKeys.Logging, "true");

        Assert.False(loggingSwitch.IsEnabled);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private sealed class MemorySettings : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new();

        public event EventHandler<SettingChangedEventArgs>? SettingChanged;

        public string GetSetting(string key, string defaultValue = "") =>
            _values.TryGetValue(key, out var value) ? value : defaultValue;

        public void SetSetting(string key, string value)
        {
            _values[key] = value;
            SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
        }
    }
}
