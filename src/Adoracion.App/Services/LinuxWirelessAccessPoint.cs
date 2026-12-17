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
using System.Text;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;
using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Starts a NetworkManager access point with shared IPv4 and a WPA-PSK key.
/// Tmds types stay in this adapter. A missing bus or a refused connection is a failure and does not throw.
/// </summary>
public sealed class LinuxWirelessAccessPoint : IWirelessAccessPoint
{
    private const string Service = "org.freedesktop.NetworkManager";
    private const string Root = "/org/freedesktop/NetworkManager";
    private const string Manager = "org.freedesktop.NetworkManager";
    private const string SettingsInterface = "org.freedesktop.NetworkManager.Settings.Connection";

    // NetworkManager's shared mode uses this address unless the connection sets another.
    private const string SharedGateway = "10.42.0.1";

    private readonly object _gate = new();
    private DBusConnection? _connection;
    private string? _settingsPath;
    private string? _activePath;

    /// <inheritdoc />
    public WirelessStart Start()
    {
        try
        {
            Stop();
            return Task.Run(StartCoreAsync).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            Stop();
            return WirelessStart.Failed("The access point did not start.");
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        DBusConnection? connection;
        string? settings;
        string? active;
        lock (_gate)
        {
            connection = _connection;
            _connection = null;
            settings = _settingsPath;
            _settingsPath = null;
            active = _activePath;
            _activePath = null;
        }

        if (connection is null)
            return;

        try
        {
            // The pool has no UI context, so waiting here cannot re-enter the operator thread.
            Task.Run(() =>
            {
                if (!string.IsNullOrEmpty(active))
                    Call(connection, Root, Manager, "DeactivateConnection", "o", writer => writer.WriteObjectPath(active));

                if (!string.IsNullOrEmpty(settings))
                    Call(connection, settings, SettingsInterface, "Delete", "", _ => { });
            }).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            // The connection is already gone. Playback continues.
        }
        finally
        {
            connection.Dispose();
        }
    }

    private async Task<WirelessStart> StartCoreAsync()
    {
        var address = DBusAddress.System;
        if (string.IsNullOrEmpty(address))
            return WirelessStart.Failed("NetworkManager is not available.");

        var ssid = RemoteCode.Ssid();
        var passphrase = RemoteCode.Passphrase();
        var connection = new DBusConnection(address);
        try
        {
            await Within(connection.ConnectAsync().AsTask()).ConfigureAwait(false);
            var settings = new Dictionary<string, Dictionary<string, VariantValue>>
            {
                ["connection"] = new()
                {
                    ["id"] = VariantValue.String(ssid),
                    ["type"] = VariantValue.String("802-11-wireless"),
                    ["autoconnect"] = VariantValue.Bool(false)
                },
                ["802-11-wireless"] = new()
                {
                    ["mode"] = VariantValue.String("ap"),
                    ["ssid"] = VariantValue.Array(Encoding.UTF8.GetBytes(ssid)),
                    ["security"] = VariantValue.String("802-11-wireless-security")
                },
                ["802-11-wireless-security"] = new()
                {
                    ["key-mgmt"] = VariantValue.String("wpa-psk"),
                    ["psk"] = VariantValue.String(passphrase)
                },
                ["ipv4"] = new()
                {
                    ["method"] = VariantValue.String("shared")
                },
                ["ipv6"] = new()
                {
                    ["method"] = VariantValue.String("ignore")
                }
            };

            var settingsPath = CallValue(
                connection,
                Root,
                Manager,
                "AddConnection",
                "a{sa{sv}}",
                writer => WriteSettings(writer, settings),
                static (message, _) => message.GetBodyReader().ReadObjectPathAsString());

            var activePath = CallValue(
                connection,
                Root,
                Manager,
                "ActivateConnection",
                "ooo",
                writer =>
                {
                    writer.WriteObjectPath(settingsPath);
                    writer.WriteObjectPath("/");
                    writer.WriteObjectPath("/");
                },
                static (message, _) => message.GetBodyReader().ReadObjectPathAsString());

            if (string.IsNullOrEmpty(activePath))
            {
                connection.Dispose();
                return WirelessStart.Failed("The access point did not report a gateway.");
            }

            lock (_gate)
            {
                _connection = connection;
                _settingsPath = settingsPath;
                _activePath = activePath;
            }

            return WirelessStart.Ready(ssid, passphrase, SharedGateway);
        }
        catch (Exception)
        {
            connection.Dispose();
            return WirelessStart.Failed("The access point did not start.");
        }
    }

    private static void WriteSettings(MessageWriter writer, Dictionary<string, Dictionary<string, VariantValue>> settings)
    {
        var outer = writer.WriteDictionaryStart();
        foreach (var group in settings)
        {
            writer.WriteDictionaryEntryStart();
            writer.WriteString(group.Key);
            writer.WriteDictionary(group.Value);
        }

        writer.WriteDictionaryEnd(outer);
    }

    private static void Call(
        DBusConnection connection,
        string path,
        string interfaceName,
        string member,
        string signature,
        Action<MessageWriter> write)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, path, interfaceName, member, signature);
        write(writer);
        connection.CallMethodAsync(writer.CreateMessage()).GetAwaiter().GetResult();
    }

    private static T CallValue<T>(
        DBusConnection connection,
        string path,
        string interfaceName,
        string member,
        string signature,
        Action<MessageWriter> write,
        MessageValueReader<T> read)
    {
        // MessageWriter is a ref struct, so the call finishes before this method returns.
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, path, interfaceName, member, signature);
        write(writer);
        return Within(connection.CallMethodAsync(writer.CreateMessage(), read, null!));
    }

    private static async Task Within(Task task)
    {
        var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(4))).ConfigureAwait(false);
        if (finished != task)
            throw new TimeoutException("NetworkManager did not answer.");

        await task.ConfigureAwait(false);
    }

    private static T Within<T>(Task<T> task)
    {
        var finished = Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(4))).GetAwaiter().GetResult();
        if (finished != task)
            throw new TimeoutException("NetworkManager did not answer.");

        return task.GetAwaiter().GetResult();
    }
}
