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
using Adoracion.Infrastructure.Services;
using Xunit;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Writes log lines to a timestamped file in a temp folder while the logging switch is on.
/// </summary>
public sealed class LoggingServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 18, 14, 21, 0, DateTimeKind.Local);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "adoracion-log-tests-" + Guid.NewGuid().ToString("N"));

    private string LogsDir => Path.Combine(_root, "logs");

    private string ExpectedPath => Path.Combine(LogsDir, "log_20261218_1421.log");

    [Fact]
    public void Log_WritesToTimestampedFileInLogDirectory()
    {
        var logger = new LoggingService(LogsDir, clock: () => Now);

        logger.Log("First entry");
        logger.Log("Second entry");

        Assert.Equal(ExpectedPath, logger.LogFilePath);
        var lines = File.ReadAllLines(ExpectedPath);
        Assert.Equal(2, lines.Length);
        Assert.Contains("First entry", lines[0]);
        Assert.Contains("Second entry", lines[1]);
    }

    [Fact]
    public void Log_WithoutDirectory_HasNullLogFilePath()
    {
        var logger = new LoggingService();

        logger.Log("Console only");

        Assert.Null(logger.LogFilePath);
    }

    [Fact]
    public void Log_SwitchOff_DoesNotCreateFile()
    {
        var logger = new LoggingService(LogsDir, new LoggingSwitch(false), () => Now);

        logger.Log("Hidden");

        Assert.False(File.Exists(ExpectedPath));
    }

    [Fact]
    public void Log_SwitchOn_WritesFile()
    {
        var logger = new LoggingService(LogsDir, new LoggingSwitch(true), () => Now);

        logger.Log("Visible");

        Assert.Contains("Visible", File.ReadAllText(ExpectedPath));
    }

    [Fact]
    public void Log_ForcedSwitch_WritesWhileToggleIsOff()
    {
        var logger = new LoggingService(LogsDir, new LoggingSwitch(false, forced: true), () => Now);

        logger.Log("Forced");

        Assert.Contains("Forced", File.ReadAllText(ExpectedPath));
    }

    [Fact]
    public void Log_SwitchChanges_TakeEffectWithoutRestart()
    {
        var loggingSwitch = new LoggingSwitch(false);
        var logger = new LoggingService(LogsDir, loggingSwitch, () => Now);

        logger.Log("Before on");
        loggingSwitch.SetToggle(true);
        logger.Log("While on");
        loggingSwitch.SetToggle(false);
        logger.Log("After off");

        var line = Assert.Single(File.ReadAllLines(ExpectedPath));
        Assert.Contains("While on", line);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
