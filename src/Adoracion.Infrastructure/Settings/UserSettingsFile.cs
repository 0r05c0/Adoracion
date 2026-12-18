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
using System.Text.Json.Nodes;
using Adoracion.Core.Settings;

namespace Adoracion.Infrastructure.Settings;

/// <summary>
/// Reads and writes the logging switch in a small JSON file that is readable before settings.db opens.
/// </summary>
public sealed class UserSettingsFile
{
    /// <summary>
    /// Gets the file name inside the app-data directory.
    /// </summary>
    public const string FileName = "UserSettings.json";

    /// <summary>
    /// Creates a reader for the JSON file at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The full path of the JSON file.</param>
    public UserSettingsFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("The settings file path is required.", nameof(path));

        Path = path;
    }

    /// <summary>
    /// Gets the full path of the JSON file.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Returns the file under the OS app-data directory.
    /// </summary>
    /// <returns>A reader for <c>UserSettings.json</c> in the app-data directory.</returns>
    public static UserSettingsFile ForAppData() =>
        new(System.IO.Path.Combine(AppDataLocation.GetDirectory(), FileName));

    /// <summary>
    /// Returns whether logging is on. A missing file, malformed JSON, or a read error returns <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/> when the logging key is <c>"true"</c> or a JSON <c>true</c>.</returns>
    public bool ReadLogging()
    {
        try
        {
            if (!File.Exists(Path))
                return false;

            if (JsonNode.Parse(File.ReadAllText(Path)) is not JsonObject root
                || root[SettingKeys.Logging] is not JsonValue value)
                return false;

            if (value.TryGetValue<bool>(out var flag))
                return flag;

            return value.TryGetValue<string>(out var text)
                && string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Stores the logging switch and keeps every other key. A write error is ignored.
    /// </summary>
    /// <param name="enabled">The new logging state.</param>
    public void WriteLogging(bool enabled)
    {
        try
        {
            var root = ReadObject();
            // The WPF app stored booleans as strings, so the file stays readable by both.
            root[SettingKeys.Logging] = enabled ? "true" : "false";
            var directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(Path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Logging setup must never stop the app.
        }
    }

    private JsonObject ReadObject()
    {
        try
        {
            if (File.Exists(Path) && JsonNode.Parse(File.ReadAllText(Path)) is JsonObject existing)
                return existing;
        }
        catch (Exception)
        {
            // A malformed file is replaced.
        }

        return new JsonObject();
    }
}
