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
using Adoracion.Core.Favorites;
using Adoracion.Core.Library;
using Microsoft.Data.Sqlite;

namespace Adoracion.Infrastructure.Favorites;

/// <summary>
/// Stores favorites in favorites.db under the app-data directory.
/// </summary>
public sealed class SqliteFavoriteStore : IFavoriteStore
{
    private readonly MediaPathComparer _comparer;
    private readonly string _databasePath;
    private readonly object _gate = new();

    /// <summary>
    /// Opens or creates favorites.db and copies a legacy file once when the app-data file is absent.
    /// </summary>
    /// <param name="appDataDirectory">The directory that will contain favorites.db.</param>
    /// <param name="comparer">The path comparer from the library scan.</param>
    /// <param name="legacyDatabasePath">An old favorites.db beside the executable.</param>
    public SqliteFavoriteStore(string appDataDirectory, MediaPathComparer comparer, string? legacyDatabasePath = null)
    {
        if (string.IsNullOrWhiteSpace(appDataDirectory))
            throw new ArgumentException("The app-data directory is required.", nameof(appDataDirectory));

        _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
        Directory.CreateDirectory(appDataDirectory);
        _databasePath = Path.Combine(appDataDirectory, "favorites.db");
        CopyLegacyDatabaseOnce(legacyDatabasePath);
        EnsureSchema();
    }

    /// <summary>
    /// Gets the favorites.db path under the app-data directory.
    /// </summary>
    public string DatabasePath => _databasePath;

    /// <summary>
    /// Adds <paramref name="path"/> when no stored path compares equal to it.
    /// </summary>
    /// <param name="path">The media path. An empty path is ignored.</param>
    public void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        lock (_gate)
        {
            if (ContainsUnlocked(path))
                return;

            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO Favorites (FilePath) VALUES (@path)";
            command.Parameters.AddWithValue("@path", path);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Removes every stored path that compares equal to <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The media path. An empty path is ignored.</param>
    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        lock (_gate)
        {
            foreach (var existing in ReadAll())
            {
                if (!_comparer.Equals(existing, path))
                    continue;

                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM Favorites WHERE FilePath = @path";
                command.Parameters.AddWithValue("@path", existing);
                command.ExecuteNonQuery();
            }
        }
    }

    /// <summary>
    /// Returns whether a stored path compares equal to <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The media path.</param>
    /// <returns>True when the path is a favorite.</returns>
    public bool Contains(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        lock (_gate)
            return ContainsUnlocked(path);
    }

    /// <summary>
    /// Returns the stored favorite paths.
    /// </summary>
    /// <returns>The favorite paths.</returns>
    public IReadOnlyList<string> GetAll()
    {
        lock (_gate)
            return ReadAll();
    }

    private bool ContainsUnlocked(string path)
    {
        foreach (var existing in ReadAll())
        {
            if (_comparer.Equals(existing, path))
                return true;
        }

        return false;
    }

    private List<string> ReadAll()
    {
        var paths = new List<string>();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT FilePath FROM Favorites";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (!reader.IsDBNull(0))
                paths.Add(reader.GetString(0));
        }

        return paths;
    }

    private void CopyLegacyDatabaseOnce(string? legacyDatabasePath)
    {
        if (File.Exists(_databasePath) || string.IsNullOrWhiteSpace(legacyDatabasePath) || !File.Exists(legacyDatabasePath))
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
        command.CommandText = "CREATE TABLE IF NOT EXISTS Favorites (FilePath TEXT PRIMARY KEY)";
        command.ExecuteNonQuery();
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
