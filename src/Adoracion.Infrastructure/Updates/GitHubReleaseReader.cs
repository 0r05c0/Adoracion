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
using System.Text.Json;
using Adoracion.Core.Updates;

namespace Adoracion.Infrastructure.Updates;

/// <summary>
/// Reads a GitHub latest-release document. The Windows package is the asset whose name ends in <c>.zip</c>.
/// </summary>
public static class GitHubReleaseReader
{
    /// <summary>
    /// Reads the tag and the Windows zip from <paramref name="json"/>.
    /// </summary>
    /// <param name="json">The body of <c>/releases/latest</c>.</param>
    /// <returns>The tag and the zip address, when one was published.</returns>
    public static AppRelease Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("tag_name", out var tagProperty))
            throw new InvalidOperationException("The release has no tag.");

        var tag = tagProperty.GetString() ?? string.Empty;
        return new AppRelease(tag, WindowsZip(root));
    }

    private static Uri? WindowsZip(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var asset in assets.EnumerateArray())
        {
            if (!asset.TryGetProperty("name", out var nameProperty))
                continue;

            var name = nameProperty.GetString();
            if (name is null || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!asset.TryGetProperty("browser_download_url", out var urlProperty))
                continue;

            if (Uri.TryCreate(urlProperty.GetString(), UriKind.Absolute, out var url))
                return url;
        }

        return null;
    }
}
