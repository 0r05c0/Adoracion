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

namespace Adoracion.Core.Remote;

/// <summary>
/// Whether the phone host is listening, and the error text when it is not.
/// </summary>
public sealed class RemoteListenResult
{
    private RemoteListenResult(bool listening, string? error)
    {
        Listening = listening;
        Error = error;
    }

    /// <summary>Gets whether the host accepted the port.</summary>
    public bool Listening { get; }

    /// <summary>Gets the error text when <see cref="Listening"/> is false.</summary>
    public string? Error { get; }

    /// <summary>
    /// Creates a result for a host that is listening.
    /// </summary>
    /// <returns>The listening result.</returns>
    public static RemoteListenResult Ok() => new(true, null);

    /// <summary>
    /// Creates a result for a host that could not listen.
    /// </summary>
    /// <param name="error">The error text. It does not contain the token.</param>
    /// <returns>The failed result.</returns>
    public static RemoteListenResult Failed(string error) => new(false, error ?? string.Empty);
}

/// <summary>
/// The local phone page. One listener binds loopback and private IPv4. The port has no listener type.
/// </summary>
public interface IRemoteControlHost
{
    /// <summary>
    /// Listens on <paramref name="port"/> for <paramref name="listenAddresses"/> and requires <paramref name="token"/>.
    /// A public address is ignored. A failed bind returns a result and does not throw.
    /// </summary>
    /// <param name="port">The TCP port.</param>
    /// <param name="listenAddresses">Loopback and private IPv4 addresses.</param>
    /// <param name="token">The query token. Requests without it are refused.</param>
    /// <returns>Whether the host is listening, and the error text when it is not.</returns>
    RemoteListenResult Start(int port, IReadOnlyList<string> listenAddresses, string token);

    /// <summary>
    /// Closes the listener and the captive-portal listener.
    /// </summary>
    void Stop();

    /// <summary>
    /// Stores <paramref name="snapshot"/> and writes it to phones that are waiting on the event stream.
    /// </summary>
    /// <param name="snapshot">The transport picture.</param>
    void Publish(RemoteSnapshot snapshot);

    /// <summary>
    /// Occurs when a phone sends a command. The call may arrive off the operator thread.
    /// </summary>
    event EventHandler<RemoteCommand>? CommandReceived;

    /// <summary>
    /// Sets the strings the phone page draws. The page is served in the saved language.
    /// </summary>
    /// <param name="upNext">The list heading.</param>
    /// <param name="trackFormat">The track count, with <c>{0}</c> for the number.</param>
    /// <param name="offline">The banner when the phone loses the host.</param>
    /// <param name="tokenPrompt">The label for entering a fresh code.</param>
    /// <param name="tokenApply">The connect button.</param>
    /// <param name="tokenBad">The message when the code is wrong or expired.</param>
    /// <param name="clearPlaylist">The overflow menu clear action.</param>
    /// <param name="clearConfirm">The confirm text before clearing.</param>
    /// <param name="openPlaylist">The overflow menu open-playlist action.</param>
    /// <param name="playlists">The list heading while browsing saved playlists.</param>
    void SetPage(
        string upNext,
        string trackFormat,
        string offline,
        string tokenPrompt,
        string tokenApply,
        string tokenBad,
        string clearPlaylist,
        string clearConfirm,
        string openPlaylist,
        string playlists);

    /// <summary>
    /// Starts a short-lived 6-digit pairing PIN. The phone trades it for the real token.
    /// Empty when the host is not listening.
    /// </summary>
    /// <returns>The PIN, or an empty string.</returns>
    string BeginPairPin();

    /// <summary>
    /// Clears any active pairing PIN.
    /// </summary>
    void ClearPairPin();

    /// <summary>
    /// Listens on port 80 and redirects captive-portal probes to <paramref name="phoneUrl"/>.
    /// A failed bind returns false and does not throw. Those paths are not served on the remote port.
    /// </summary>
    /// <param name="phoneUrl">The tokenized phone page.</param>
    /// <returns>True when port 80 is listening.</returns>
    bool TryStartCaptive(string phoneUrl);
}
