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
using System.Net;
using System.Net.Sockets;

namespace Adoracion.Core.Remote;

/// <summary>
/// Tokens, passphrases, and the addresses the phone remote may use.
/// The token alphabet leaves out characters that look alike. The token is not a setting.
/// </summary>
public static class RemoteCode
{
    /// <summary>
    /// Gets the characters used for a token and a passphrase. Zero, one, and the letters that look like them are absent.
    /// </summary>
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    /// <summary>
    /// Gets the port used when the saved port is missing or outside 1–65535.
    /// </summary>
    public const int DefaultPort = 8765;

    /// <summary>
    /// Gets how long a pairing PIN stays valid.
    /// </summary>
    public static readonly TimeSpan PairPinLifetime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets how many wrong PIN attempts are allowed before the PIN is cleared.
    /// </summary>
    public const int PairPinMaxAttempts = 5;

    /// <summary>
    /// Creates an 8-character token.
    /// </summary>
    /// <param name="random">The source of characters. Tests pass this. The app uses <see cref="Random.Shared"/>.</param>
    /// <returns>The token.</returns>
    public static string Token(Random? random = null) => Draw(8, random);

    /// <summary>
    /// Creates a 6-digit pairing PIN for a short window.
    /// </summary>
    /// <param name="random">The source of digits. Tests pass this.</param>
    /// <returns>The PIN.</returns>
    public static string PairPin(Random? random = null)
    {
        var source = random ?? Random.Shared;
        return source.Next(0, 1_000_000).ToString("D6");
    }

    /// <summary>
    /// Creates a 10-character WPA2 passphrase from the same alphabet as <see cref="Token"/>.
    /// </summary>
    /// <param name="random">The source of characters. Tests pass this.</param>
    /// <returns>The passphrase.</returns>
    public static string Passphrase(Random? random = null) => Draw(10, random);

    /// <summary>
    /// Creates an access-point name: <c>DIRECT-Adoracion-</c> and four digits.
    /// </summary>
    /// <param name="random">The source of the four digits. Tests pass this.</param>
    /// <returns>The network name.</returns>
    public static string Ssid(Random? random = null)
    {
        var source = random ?? Random.Shared;
        return "DIRECT-Adoracion-" + source.Next(0, 10000).ToString("D4");
    }

    /// <summary>
    /// Builds the Wi-Fi QR text for <paramref name="ssid"/> and <paramref name="passphrase"/>.
    /// </summary>
    /// <param name="ssid">The access-point name.</param>
    /// <param name="passphrase">The WPA2 passphrase.</param>
    /// <returns>The <c>WIFI:</c> payload.</returns>
    public static string WifiPayload(string ssid, string passphrase) =>
        "WIFI:T:WPA;S:" + ssid + ";P:" + passphrase + ";;";

    /// <summary>
    /// Returns the port when it is inside 1–65535, and <see cref="DefaultPort"/> otherwise.
    /// </summary>
    /// <param name="text">The saved port.</param>
    /// <returns>A port the host can bind.</returns>
    public static int PortOrDefault(string? text)
    {
        if (int.TryParse(text, out var port) && port is >= 1 and <= 65535)
            return port;

        return DefaultPort;
    }

    /// <summary>
    /// Returns whether <paramref name="text"/> is a loopback or private IPv4 address.
    /// A public address is not a listen address.
    /// </summary>
    /// <param name="text">The address text.</param>
    /// <returns>True for loopback and RFC 1918.</returns>
    public static bool IsListenAddress(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !IPAddress.TryParse(text, out var address))
            return false;

        return IsLoopback(address) || IsPrivate(address);
    }

    /// <summary>
    /// Returns whether <paramref name="address"/> is an IPv4 loopback address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>True for 127.0.0.0/8.</returns>
    public static bool IsLoopback(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        return address.GetAddressBytes()[0] == 127;
    }

    /// <summary>
    /// Returns whether <paramref name="address"/> is an RFC 1918 IPv4 address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>True for 10/8, 172.16/12, and 192.168/16.</returns>
    public static bool IsPrivate(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var bytes = address.GetAddressBytes();
        if (bytes[0] == 10)
            return true;

        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            return true;

        return bytes[0] == 192 && bytes[1] == 168;
    }

    private static string Draw(int length, Random? random)
    {
        var source = random ?? Random.Shared;
        var chars = new char[length];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[source.Next(Alphabet.Length)];

        return new string(chars);
    }
}
