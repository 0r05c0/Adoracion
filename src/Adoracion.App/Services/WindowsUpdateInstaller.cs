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
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;
using Adoracion.Core.Updates;

namespace Adoracion.App.Services;

/// <summary>
/// Downloads the Windows zip, then starts a script that copies it after this process exits.
/// </summary>
public sealed class WindowsUpdateInstaller : IUpdateInstaller
{
    private readonly HttpClient _http;

    /// <summary>
    /// Creates an installer.
    /// </summary>
    /// <param name="http">The client that downloads the zip. Null creates one for this installer.</param>
    public WindowsUpdateInstaller(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Adoracion");
    }

    /// <summary>
    /// Downloads <paramref name="packageUrl"/>, writes the update script, starts it, and exits.
    /// </summary>
    /// <param name="packageUrl">The Windows zip from the release.</param>
    /// <param name="progress">Receives the download percentage. Null skips progress.</param>
    public async Task InstallAsync(Uri packageUrl, IProgress<int>? progress)
    {
        var temp = Path.Combine(Path.GetTempPath(), "adoracion-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var zipPath = Path.Combine(temp, "update.zip");
        var extractPath = Path.Combine(temp, "extracted");
        await DownloadAsync(packageUrl, zipPath, progress).ConfigureAwait(false);
        ZipFile.ExtractToDirectory(zipPath, extractPath);

        var executable = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "Adoracion.App.exe");
        var script = WindowsUpdateScript.Build(
            Environment.ProcessId,
            extractPath,
            AppContext.BaseDirectory,
            executable);
        var scriptPath = Path.Combine(Path.GetTempPath(), "adoracion-update.bat");
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c \"" + scriptPath + "\"",
            CreateNoWindow = true,
            UseShellExecute = false
        });
        Environment.Exit(0);
    }

    private async Task DownloadAsync(Uri packageUrl, string destination, IProgress<int>? progress)
    {
        using var response = await _http.GetAsync(packageUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 8192, useAsync: true);
        var buffer = new byte[8192];
        long read = 0;
        int count;
        while ((count = await input.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, count)).ConfigureAwait(false);
            read += count;
            if (total is > 0)
                progress?.Report((int)(read * 100 / total.Value));
        }

        progress?.Report(100);
    }
}
