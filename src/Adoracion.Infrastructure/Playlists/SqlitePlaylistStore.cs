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
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Microsoft.Data.Sqlite;

namespace Adoracion.Infrastructure.Playlists;

/// <summary>
/// Stores named playlists in playlists.db under the app-data directory.
/// </summary>
public sealed class SqlitePlaylistStore : IPlaylistStore
{
    private readonly string _databasePath;
    private readonly object _gate = new();

    /// <summary>
    /// Opens or creates playlists.db, copies a legacy file once, and migrates a name-keyed schema.
    /// </summary>
    /// <param name="appDataDirectory">The directory that will contain playlists.db.</param>
    /// <param name="legacyDatabasePath">An old playlists.db beside the executable.</param>
    public SqlitePlaylistStore(string appDataDirectory, string? legacyDatabasePath = null)
    {
        if (string.IsNullOrWhiteSpace(appDataDirectory))
            throw new ArgumentException("The app-data directory is required.", nameof(appDataDirectory));

        Directory.CreateDirectory(appDataDirectory);
        _databasePath = Path.Combine(appDataDirectory, "playlists.db");
        CopyLegacyDatabaseOnce(legacyDatabasePath);
        using var connection = Open();
        MigrateNameKeyedSchema(connection);
        EnsureSchema(connection);
    }

    /// <summary>
    /// Gets the playlists.db path under the app-data directory.
    /// </summary>
    public string DatabasePath => _databasePath;

    /// <summary>
    /// Replaces the items of <paramref name="name"/> and keeps the name when it already exists.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <param name="items">The items in playback order.</param>
    public void Save(string name, IReadOnlyList<MediaFile> items)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The playlist name is required.", nameof(name));

        ArgumentNullException.ThrowIfNull(items);
        lock (_gate)
        {
            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            var playlistId = EnsurePlaylist(connection, transaction, name);
            using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM PlaylistItems WHERE PlaylistId = @id";
                delete.Parameters.AddWithValue("@id", playlistId);
                delete.ExecuteNonQuery();
            }

            var order = 0;
            foreach (var item in items)
            {
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    """
                    INSERT INTO PlaylistItems (PlaylistId, FileName, FilePath, Duration, SortOrder)
                    VALUES (@id, @name, @path, @duration, @order)
                    """;
                insert.Parameters.AddWithValue("@id", playlistId);
                insert.Parameters.AddWithValue("@name", item.Name ?? string.Empty);
                insert.Parameters.AddWithValue("@path", item.FilePath ?? string.Empty);
                insert.Parameters.AddWithValue("@duration", item.Duration ?? string.Empty);
                insert.Parameters.AddWithValue("@order", order);
                insert.ExecuteNonQuery();
                order++;
            }

            transaction.Commit();
        }
    }

    /// <summary>
    /// Returns the saved playlist names in alphabetical order.
    /// </summary>
    /// <returns>The playlist names.</returns>
    public IReadOnlyList<string> ListNames()
    {
        lock (_gate)
        {
            var names = new List<string>();
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT Name FROM Playlists ORDER BY Name";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                names.Add(reader.GetString(0));

            return names;
        }
    }

    /// <summary>
    /// Returns the items of <paramref name="name"/> in saved order.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>The items, or an empty list when the name is missing.</returns>
    public IReadOnlyList<MediaFile> Load(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return [];

        lock (_gate)
        {
            var items = new List<MediaFile>();
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT PlaylistItems.FileName, PlaylistItems.FilePath, PlaylistItems.Duration, PlaylistItems.SortOrder
                FROM PlaylistItems
                JOIN Playlists ON Playlists.Id = PlaylistItems.PlaylistId
                WHERE Playlists.Name = @name
                ORDER BY PlaylistItems.SortOrder
                """;
            command.Parameters.AddWithValue("@name", name);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var path = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                items.Add(new MediaFile
                {
                    Name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0),
                    FilePath = path,
                    Duration = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    Type = MediaClassifier.DetermineMediaType(path)
                });
            }

            return items;
        }
    }

    /// <summary>
    /// Deletes the playlist and its items.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    public void Delete(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        lock (_gate)
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Playlists WHERE Name = @name";
            command.Parameters.AddWithValue("@name", name);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Returns whether a playlist named <paramref name="name"/> is stored.
    /// </summary>
    /// <param name="name">The playlist name.</param>
    /// <returns>True when the name is stored.</returns>
    public bool Exists(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        lock (_gate)
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(1) FROM Playlists WHERE Name = @name";
            command.Parameters.AddWithValue("@name", name);
            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }
    }

    private static long EnsurePlaylist(SqliteConnection connection, SqliteTransaction transaction, string name)
    {
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = "INSERT OR IGNORE INTO Playlists (Name) VALUES (@name)";
            insert.Parameters.AddWithValue("@name", name);
            insert.ExecuteNonQuery();
        }

        using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = "SELECT Id FROM Playlists WHERE Name = @name";
        select.Parameters.AddWithValue("@name", name);
        return (long)select.ExecuteScalar()!;
    }

    private void MigrateNameKeyedSchema(SqliteConnection connection)
    {
        if (!TableExists(connection, "Playlists") || ColumnExists(connection, "Playlists", "Id"))
            return;

        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "ALTER TABLE Playlists RENAME TO OldPlaylists;");
        Execute(connection, transaction, "CREATE TABLE Playlists (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT UNIQUE NOT NULL);");
        Execute(connection, transaction, "INSERT INTO Playlists (Name) SELECT Name FROM OldPlaylists;");
        if (TableExists(connection, "PlaylistItems", transaction))
        {
            Execute(connection, transaction, "ALTER TABLE PlaylistItems RENAME TO OldPlaylistItems;");
            Execute(connection, transaction,
                """
                CREATE TABLE PlaylistItems (
                    PlaylistId INTEGER,
                    FileName TEXT,
                    FilePath TEXT,
                    Duration TEXT,
                    SortOrder INTEGER,
                    FOREIGN KEY(PlaylistId) REFERENCES Playlists(Id) ON DELETE CASCADE
                );
                """);
            Execute(connection, transaction,
                """
                INSERT INTO PlaylistItems (PlaylistId, FileName, FilePath, Duration, SortOrder)
                SELECT P.Id, OPI.FileName, OPI.FilePath, OPI.Duration, OPI.SortOrder
                FROM OldPlaylistItems OPI
                JOIN Playlists P ON OPI.PlaylistName = P.Name;
                """);
            Execute(connection, transaction, "DROP TABLE OldPlaylistItems;");
        }

        Execute(connection, transaction, "DROP TABLE OldPlaylists;");
        transaction.Commit();
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        Execute(connection, null,
            """
            CREATE TABLE IF NOT EXISTS Playlists (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT UNIQUE NOT NULL
            );
            CREATE TABLE IF NOT EXISTS PlaylistItems (
                PlaylistId INTEGER,
                FileName TEXT,
                FilePath TEXT,
                Duration TEXT,
                SortOrder INTEGER,
                FOREIGN KEY(PlaylistId) REFERENCES Playlists(Id) ON DELETE CASCADE
            );
            """);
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

    private static bool TableExists(SqliteConnection connection, string name, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name";
        command.Parameters.AddWithValue("@name", name);
        return command.ExecuteScalar() is not null;
    }

    private static bool ColumnExists(SqliteConnection connection, string table, string column)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({table});";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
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
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }
}
