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
using System.Net;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace Adoracion.App.Services;

/// <summary>
/// Lets the current Windows user listen on a port. http.sys refuses the prefix until it is reserved.
/// The reservation does not include the phone token.
/// </summary>
public static class WindowsUrlReservation
{
    /// <summary>
    /// Returns whether <paramref name="error"/> is the Windows refusal to listen.
    /// </summary>
    /// <param name="error">The exception thrown by the listener.</param>
    /// <returns>True when Windows denied the prefix.</returns>
    public static bool IsAccessDenied(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (error is HttpListenerException listener && listener.ErrorCode == 5)
            return true;

        if (error is UnauthorizedAccessException)
            return true;

        return error.Message.Contains("Access is denied", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reserves <paramref name="port"/> for the current user. Off Windows this does nothing.
    /// An account that cannot reserve it is asked once. A test run does not ask.
    /// </summary>
    /// <param name="port">The phone port.</param>
    /// <returns>True when the reservation is in place.</returns>
    public static bool TryAdd(int port)
    {
        if (!OperatingSystem.IsWindows() || port is < 1 or > 65535)
            return false;

        var sid = CurrentUser();
        if (sid.Length == 0)
            return false;

        // GX is the listen right. The strong wildcard covers the loopback and private prefixes.
        var prefix = "http://+:" + port.ToString() + "/";
        var sddl = "D:(A;;GX;;;" + sid + ")";
        if (Add(prefix, sddl, elevate: false))
            return true;

        if (!MayAsk())
            return false;

        return Add(prefix, sddl, elevate: true);
    }

    [SupportedOSPlatform("windows")]
    private static string CurrentUser()
    {
        try
        {
            return WindowsIdentity.GetCurrent().User?.Value ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static bool MayAsk() =>
        Environment.UserInteractive
        && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))
        && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));

    private static bool Add(string prefix, string sddl, bool elevate)
    {
        try
        {
            var info = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe"),
                Arguments = "http add urlacl url=" + prefix + " sddl=\"" + sddl + "\"",
                UseShellExecute = elevate,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            if (elevate)
                info.Verb = "runas";
            else
            {
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
            }

            using var process = Process.Start(info);
            if (process is null)
                return false;

            if (!elevate)
            {
                var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();
                return process.ExitCode == 0 || output.Contains("183", StringComparison.Ordinal);
            }

            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception)
        {
            // The operator dismissed the prompt, or netsh is missing. The switch stays off.
            return false;
        }
    }
}
