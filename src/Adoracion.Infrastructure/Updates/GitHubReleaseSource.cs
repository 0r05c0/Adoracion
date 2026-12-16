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

using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Adoracion.Core.Updates;

namespace Adoracion.Infrastructure.Updates;

/// <summary>
/// Reads the latest stable release from GitHub. Drafts and prereleases are not part of that response.
/// </summary>
public sealed class GitHubReleaseSource : IReleaseSource
{
    private readonly HttpClient _http;

    /// <summary>
    /// Creates a source. GitHub refuses a request that has no user agent, so this sends <c>Adoracion</c>.
    /// </summary>
    /// <param name="http">The client. Null creates one for the life of this source.</param>
    public GitHubReleaseSource(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Adoracion");

        if (!_http.DefaultRequestHeaders.Accept.Contains(new MediaTypeWithQualityHeaderValue("application/vnd.github+json")))
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <summary>
    /// Returns the latest stable release. A failed response throws.
    /// </summary>
    /// <returns>The tag and the Windows zip, when one was published.</returns>
    public async Task<AppRelease> GetLatestAsync()
    {
        using var response = await _http.GetAsync(ReleaseCatalog.LatestApi).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return GitHubReleaseReader.Read(json);
    }
}
