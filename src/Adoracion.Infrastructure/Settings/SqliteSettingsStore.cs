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
using System.Text.Json;
using Adoracion.Core.Settings;
using Microsoft.Data.Sqlite;

namespace Adoracion.Infrastructure.Settings;

/// <summary>
/// Stores settings in a SQLite file under the app-data directory.
/// </summary>
public sealed class SqliteSettingsStore : ISettingsStore
{
    private readonly object _gate = new();
    private readonly string _databasePath;

    /// <summary>
    /// Opens or creates settings.db, copies a legacy file once, and imports missing JSON keys once.
    /// </summary>
    /// <param name="appDataDirectory">The directory that will contain settings.db.</param>
    /// <param name="legacyDatabasePath">An old settings.db beside the executable. Copied only when the app-data file is absent.</param>
    /// <param name="userSettingsJsonPath">A UserSettings.json file. Each key is imported only when the database has no row for it.</param>
    public SqliteSettingsStore(string appDataDirectory, string? legacyDatabasePath = null, string? userSettingsJsonPath = null)
    {
        if (string.IsNullOrWhiteSpace(appDataDirectory))
            throw new ArgumentException("The app-data directory is required.", nameof(appDataDirectory));

        Directory.CreateDirectory(appDataDirectory);
        _databasePath = Path.Combine(appDataDirectory, "settings.db");
        CopyLegacyDatabaseOnce(legacyDatabasePath);
        EnsureSchema();
        ImportMissingJsonKeys(userSettingsJsonPath);
    }

    /// <summary>
    /// Gets the settings.db path. It lives under the app-data directory given to the constructor.
    /// </summary>
    public string DatabasePath => _databasePath;

    /// <summary>
    /// Occurs after a setting value changes.
    /// </summary>
    public event EventHandler<SettingChangedEventArgs>? SettingChanged;

    /// <summary>
    /// Returns the stored value, or <paramref name="defaultValue"/> when the key is missing.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="defaultValue">The value used when the key has no row.</param>
    /// <returns>The stored value, or the default.</returns>
    public string GetSetting(string key, string defaultValue = "")
    {
        if (string.IsNullOrEmpty(key))
            return defaultValue;

        lock (_gate)
        {
            return TryRead(key, out var value) ? value : defaultValue;
        }
    }

    /// <summary>
    /// Stores <paramref name="value"/> for <paramref name="key"/> and notifies listeners when it changes.
    /// </summary>
    /// <param name="key">The setting key. An empty key is ignored.</param>
    /// <param name="value">The new value.</param>
    public void SetSetting(string key, string value)
    {
        if (string.IsNullOrEmpty(key))
            return;

        var stored = value ?? string.Empty;
        lock (_gate)
        {
            if (TryRead(key, out var existing) && existing == stored)
                return;

            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO AppSettings (SettingKey, SettingValue)
                VALUES (@key, @value)
                ON CONFLICT(SettingKey) DO UPDATE SET SettingValue = @value
                """;
            command.Parameters.AddWithValue("@key", key);
            command.Parameters.AddWithValue("@value", stored);
            command.ExecuteNonQuery();
        }

        SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
    }

    private void CopyLegacyDatabaseOnce(string? legacyDatabasePath)
    {
        if (File.Exists(_databasePath))
            return;
        if (string.IsNullOrWhiteSpace(legacyDatabasePath) || !File.Exists(legacyDatabasePath))
            return;

        var legacyFullPath = Path.GetFullPath(legacyDatabasePath);
        if (string.Equals(legacyFullPath, Path.GetFullPath(_databasePath), StringComparison.OrdinalIgnoreCase))
            return;

        File.Copy(legacyFullPath, _databasePath);
    }

    private void EnsureSchema()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS AppSettings (
                SettingKey TEXT PRIMARY KEY,
                SettingValue TEXT
            )
            """;
        command.ExecuteNonQuery();
    }

    private void ImportMissingJsonKeys(string? userSettingsJsonPath)
    {
        if (string.IsNullOrWhiteSpace(userSettingsJsonPath) || !File.Exists(userSettingsJsonPath))
            return;

        Dictionary<string, string>? settings;
        try
        {
            settings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(userSettingsJsonPath));
        }
        catch (JsonException)
        {
            return;
        }

        if (settings is null)
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var pair in settings)
        {
            if (string.IsNullOrEmpty(pair.Key))
                continue;

            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                INSERT INTO AppSettings (SettingKey, SettingValue)
                SELECT @key, @value
                WHERE NOT EXISTS (SELECT 1 FROM AppSettings WHERE SettingKey = @key)
                """;
            command.Parameters.AddWithValue("@key", pair.Key);
            command.Parameters.AddWithValue("@value", pair.Value ?? string.Empty);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private bool TryRead(string key, out string value)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT SettingValue FROM AppSettings WHERE SettingKey = @key";
        command.Parameters.AddWithValue("@key", key);
        var result = command.ExecuteScalar();
        if (result is string text)
        {
            value = text;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Pooling = false
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }
}
