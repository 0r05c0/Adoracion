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
using System.Text.Json;
using Adoracion.Infrastructure.Settings;
using Xunit;

namespace Adoracion.IntegrationTests;

/// <summary>
/// Reads and writes EnableLogging in a temp UserSettings.json without opening settings.db.
/// </summary>
public sealed class UserSettingsFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "adoracion-usersettings-" + Guid.NewGuid().ToString("N"));

    private string JsonPath => Path.Combine(_root, UserSettingsFile.FileName);

    [Fact]
    public void ReadLogging_MissingFile_ReturnsFalse()
    {
        Assert.False(new UserSettingsFile(JsonPath).ReadLogging());
    }

    [Fact]
    public void ReadLogging_MalformedJson_ReturnsFalse()
    {
        Write("{ not json");

        Assert.False(new UserSettingsFile(JsonPath).ReadLogging());
    }

    [Theory]
    [InlineData("{ \"EnableLogging\": \"true\" }", true)]
    [InlineData("{ \"EnableLogging\": \"TRUE\" }", true)]
    [InlineData("{ \"EnableLogging\": true }", true)]
    [InlineData("{ \"EnableLogging\": \"false\" }", false)]
    [InlineData("{ \"EnableLogging\": 1 }", false)]
    [InlineData("{ \"Crossfade\": \"true\" }", false)]
    [InlineData("[]", false)]
    public void ReadLogging_ReadsStringOrBoolean(string json, bool expected)
    {
        Write(json);

        Assert.Equal(expected, new UserSettingsFile(JsonPath).ReadLogging());
    }

    [Fact]
    public void WriteLogging_KeepsOtherKeys()
    {
        Write("{ \"EnableLogging\": \"false\", \"ThemeName\": \"default\" }");
        var file = new UserSettingsFile(JsonPath);

        file.WriteLogging(true);

        Assert.True(file.ReadLogging());
        using var document = JsonDocument.Parse(File.ReadAllText(JsonPath));
        Assert.Equal("default", document.RootElement.GetProperty("ThemeName").GetString());
        Assert.Equal("true", document.RootElement.GetProperty("EnableLogging").GetString());
    }

    [Fact]
    public void WriteLogging_MissingFolder_CreatesFile()
    {
        var file = new UserSettingsFile(JsonPath);

        file.WriteLogging(true);

        Assert.True(file.ReadLogging());
    }

    [Fact]
    public void WriteLogging_MalformedFile_IsReplaced()
    {
        Write("{ not json");
        var file = new UserSettingsFile(JsonPath);

        file.WriteLogging(true);

        Assert.True(file.ReadLogging());
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(JsonPath, json);
    }
}
