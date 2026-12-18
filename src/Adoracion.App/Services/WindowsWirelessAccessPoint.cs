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
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Starts a Windows access point through Wi-Fi Direct Legacy AP in a helper PowerShell process.
/// A failure sets no gateway and does not throw.
/// </summary>
public sealed class WindowsWirelessAccessPoint : IWirelessAccessPoint
{
    // Used when Windows has not published an address on the virtual adapter within the wait.
    private const string DefaultGateway = "192.168.137.1";

    private readonly ILoggingService? _log;
    private readonly object _gate = new();
    private Process? _wifiDirectProcess;

    /// <summary>
    /// Creates a Windows access-point adapter.
    /// </summary>
    /// <param name="log">Optional logger for diagnostics.</param>
    public WindowsWirelessAccessPoint(ILoggingService? log = null)
    {
        _log = log;
    }

    /// <inheritdoc />
    public WirelessStart Start()
    {
        if (!OperatingSystem.IsWindows())
            return WirelessStart.Failed("The access point is not available on this system.");

        try
        {
            Stop();
            var ssid = RemoteCode.Ssid();
            var passphrase = RemoteCode.Passphrase();
            return TryStartWifiDirect(ssid, passphrase);
        }
        catch (Exception ex)
        {
            Log($"Windows AP start failed: {ex.Message}");
            Stop();
            return WirelessStart.Failed($"The access point did not start ({ex.Message}).");
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        Process? process;
        lock (_gate)
        {
            process = _wifiDirectProcess;
            _wifiDirectProcess = null;
        }

        if (process is null)
            return;

        try
        {
            if (!process.HasExited)
            {
                try
                {
                    process.StandardInput.WriteLine("STOP");
                    process.StandardInput.Close();
                }
                catch (Exception)
                {
                    // Stdin may already be closed.
                }

                if (!process.WaitForExit(1500))
                    process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception)
        {
            // The helper process is already gone.
        }
        finally
        {
            process.Dispose();
        }
    }

    private WirelessStart TryStartWifiDirect(string ssid, string passphrase)
    {
        // Escape single quotes for PowerShell single-quoted literals.
        var safeSsid = ssid.Replace("'", "''", StringComparison.Ordinal);
        var safePass = passphrase.Replace("'", "''", StringComparison.Ordinal);

        var script = $$"""
            $ErrorActionPreference = 'Stop'
            try {
                [Windows.Devices.WiFiDirect.WiFiDirectAdvertisementPublisher, Windows.Devices.WiFiDirect, ContentType=WindowsRuntime] | Out-Null
                [Windows.Security.Credentials.PasswordCredential, Windows.Security.Credentials, ContentType=WindowsRuntime] | Out-Null
                $pub = [Windows.Devices.WiFiDirect.WiFiDirectAdvertisementPublisher]::new()
                $pub.Advertisement.IsAutonomousGroupOwnerEnabled = $true
                $pub.Advertisement.LegacySettings.IsEnabled = $true
                $pub.Advertisement.LegacySettings.Ssid = '{{safeSsid}}'
                $cred = [Windows.Security.Credentials.PasswordCredential]::new()
                $cred.Password = '{{safePass}}'
                $pub.Advertisement.LegacySettings.Passphrase = $cred

                $pub.Start()
                $deadline = [DateTime]::UtcNow.AddSeconds(5)
                $status = $pub.Status.ToString()
                while ($status -ne 'Started' -and $status -ne 'Aborted' -and [DateTime]::UtcNow -lt $deadline) {
                    Start-Sleep -Milliseconds 100
                    $status = $pub.Status.ToString()
                }

                if ($status -eq 'Started') {
                    [Console]::Out.WriteLine('STARTED')
                    [Console]::Out.Flush()
                    [Console]::In.ReadLine() | Out-Null
                    try { $pub.Stop() } catch {}
                } else {
                    $iface = (netsh wlan show interfaces 2>$null | Out-String)
                    if ($iface -match 'Software Off|Hardware Off') {
                        [Console]::Out.WriteLine('ABORTED:RadioNotAvailable')
                    } else {
                        [Console]::Out.WriteLine('ABORTED:' + $status)
                    }
                    [Console]::Out.Flush()
                }
            } catch {
                [Console]::Out.WriteLine('ERROR:' + $_.Exception.Message)
                [Console]::Out.Flush()
            }
            """;

        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {encoded}",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        Process? process = null;
        try
        {
            process = Process.Start(startInfo);
            if (process is null)
            {
                Log("Windows Wi-Fi Direct AP failed: could not start powershell.exe.");
                return WirelessStart.Failed("The access point did not start (could not launch Wi-Fi Direct helper).");
            }

            var lineTask = process.StandardOutput.ReadLineAsync();
            if (!lineTask.Wait(TimeSpan.FromSeconds(8)))
            {
                Log("Windows Wi-Fi Direct AP timed out waiting for status.");
                KillQuietly(process);
                return WirelessStart.Failed("The access point timed out while starting.");
            }

            var line = lineTask.Result ?? string.Empty;
            if (string.Equals(line, "STARTED", StringComparison.Ordinal))
            {
                lock (_gate)
                    _wifiDirectProcess = process;

                var gateway = WaitForGateway();
                Log($"Windows Wi-Fi Direct AP started (SSID: {ssid}, Gateway: {gateway}).");
                return WirelessStart.Ready(ssid, passphrase, gateway);
            }

            var stderr = process.StandardError.ReadToEnd().Trim();
            KillQuietly(process);
            Log($"Windows Wi-Fi Direct AP did not start: {line} {stderr}".Trim());

            if (line.Contains("RadioNotAvailable", StringComparison.OrdinalIgnoreCase))
                return WirelessStart.Failed("Wi-Fi is turned off. Turn on Wi-Fi and try again.");

            if (line.Contains("ResourceInUse", StringComparison.OrdinalIgnoreCase))
                return WirelessStart.Failed("Wi-Fi is busy. Turn off Mobile Hotspot or disconnect Wi-Fi Direct and try again.");

            if (line.StartsWith("ABORTED:", StringComparison.Ordinal))
                return WirelessStart.Failed($"The access point did not start ({line["ABORTED:".Length..]}).");

            if (line.StartsWith("ERROR:", StringComparison.Ordinal))
                return WirelessStart.Failed($"The access point did not start ({line["ERROR:".Length..]}).");

            return WirelessStart.Failed("The access point did not start.");
        }
        catch (Exception ex)
        {
            if (process is not null)
                KillQuietly(process);
            Log($"Windows Wi-Fi Direct AP exception: {ex.Message}");
            return WirelessStart.Failed($"The access point did not start ({ex.Message}).");
        }
    }

    private void Log(string message)
    {
        _log?.Log(message);
        Console.Error.WriteLine($"[AP] {message}");
    }

    private static void KillQuietly(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // Process already exited.
        }
        finally
        {
            process.Dispose();
        }
    }

    private static string WaitForGateway()
    {
        for (var i = 0; i < 6; i++)
        {
            var found = FindVirtualGateway();
            if (found is not null)
                return found;

            Thread.Sleep(250);
        }

        return DefaultGateway;
    }

    private static string? FindVirtualGateway()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                var description = nic.Description;
                if (description.IndexOf("Hosted", StringComparison.OrdinalIgnoreCase) < 0
                    && description.IndexOf("Direct", StringComparison.OrdinalIgnoreCase) < 0
                    && description.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    var address = unicast.Address;
                    if (address.AddressFamily == AddressFamily.InterNetwork && RemoteCode.IsPrivate(address))
                        return address.ToString();
                }
            }
        }
        catch (NetworkInformationException)
        {
            return null;
        }

        return null;
    }
}
