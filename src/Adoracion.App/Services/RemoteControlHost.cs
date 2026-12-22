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
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core.Remote;

namespace Adoracion.App.Services;

/// <summary>
/// Serves the phone page on loopback and private IPv4.
/// Uses sockets so Windows does not need an http.sys reservation. A request without the token is refused.
/// The token is not logged.
/// </summary>
public sealed class RemoteControlHost : IRemoteControlHost
{
    private const string PageResource = "Adoracion.App.Remote.phone.html";
    private const string FaviconResource = "Adoracion.App.Remote.favicon.ico";
    private static readonly string[] CaptivePaths =
    [
        "/generate_204",
        "/gen_204",
        "/hotspot-detect.html",
        "/connecttest.txt",
        "/ncsi.txt"
    ];

    private readonly object _gate = new();
    private readonly Func<DateTime> _utcNow;
    private readonly List<NetworkStream> _events = new();
    private readonly List<TcpListener> _listeners = new();
    private readonly List<TcpListener> _captives = new();
    private int _generation;
    private int _captiveGeneration;
    private string _token = string.Empty;
    private string _pairPin = string.Empty;
    private DateTime _pairPinExpiresUtc;
    private int _pairPinAttempts;
    private const string TokenCookie = "adoracion_k";
    private string _upNext = "Playlist";
    private string _trackFormat = "{0} Tracks";
    private string _offline = "You're offline — Reconnect";
    private string _tokenPrompt = "Enter the pairing code from Settings";
    private string _tokenApply = "Connect";
    private string _tokenBad = "That code is not active. Create a new pairing code.";
    private string _clearPlaylist = "Clear playlist";
    private string _clearConfirm = "Clear the playlist?";
    private string _openPlaylist = "Open playlist";
    private string _playlists = "PLAYLISTS";
    private string? _page;
    private byte[]? _favicon;
    private RemoteSnapshot? _snapshot;
    private RemoteSnapshot? _pending;
    private int _sending;
    private List<string> _addresses = new();
    private string? _captiveUrl;

    /// <summary>
    /// Creates the host.
    /// </summary>
    /// <param name="utcNow">The clock for pairing PIN expiry. Tests pass this.</param>
    public RemoteControlHost(Func<DateTime>? utcNow = null) =>
        _utcNow = utcNow ?? (() => DateTime.UtcNow);

    /// <inheritdoc />
    public event EventHandler<RemoteCommand>? CommandReceived;

    /// <inheritdoc />
    public RemoteListenResult Start(int port, IReadOnlyList<string> listenAddresses, string token)
    {
        ArgumentNullException.ThrowIfNull(listenAddresses);
        Stop();
        if (port is < 1 or > 65535 || string.IsNullOrEmpty(token))
            return RemoteListenResult.Failed("The remote could not listen.");

        var addresses = ListenAddresses(listenAddresses);
        if (addresses.Count == 0)
            return RemoteListenResult.Failed("The remote could not listen.");

        var opened = new List<TcpListener>();
        try
        {
            foreach (var address in addresses)
            {
                if (!IPAddress.TryParse(address, out var ip))
                    continue;

                var listener = new TcpListener(ip, port);
                listener.Start();
                opened.Add(listener);
            }
        }
        catch (Exception ex)
        {
            foreach (var listener in opened)
                Close(listener);

            var message = string.IsNullOrWhiteSpace(ex.Message) ? "The remote could not listen." : ex.Message;
            return RemoteListenResult.Failed(message);
        }

        if (opened.Count == 0)
            return RemoteListenResult.Failed("The remote could not listen.");

        var generation = Interlocked.Increment(ref _generation);
        lock (_gate)
        {
            _listeners.AddRange(opened);
            _token = token;
            _addresses = addresses;
        }

        foreach (var listener in opened)
            _ = Task.Run(() => AcceptLoop(listener, generation, captive: false));

        return RemoteListenResult.Ok();
    }

    /// <inheritdoc />
    public void Stop()
    {
        Interlocked.Increment(ref _generation);
        Interlocked.Increment(ref _captiveGeneration);
        List<TcpListener> listeners;
        List<TcpListener> captives;
        List<NetworkStream> streams;
        lock (_gate)
        {
            listeners = new List<TcpListener>(_listeners);
            _listeners.Clear();
            captives = new List<TcpListener>(_captives);
            _captives.Clear();
            _token = string.Empty;
            ClearPairPinLocked();
            _captiveUrl = null;
            streams = new List<NetworkStream>(_events);
            _events.Clear();
        }

        foreach (var listener in listeners)
            Close(listener);
        foreach (var listener in captives)
            Close(listener);
        foreach (var stream in streams)
            Close(stream);
    }

    /// <inheritdoc />
    public void Publish(RemoteSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate)
        {
            _snapshot = snapshot.Merge(_snapshot);
            _pending = snapshot;
        }

        // A slow phone must not stall the caller. One worker writes the newest snapshot and drops any that arrived while it was writing.
        if (Interlocked.CompareExchange(ref _sending, 1, 0) == 0)
            _ = Task.Run(SendLoop);
    }

    /// <inheritdoc />
    public void SetPage(
        string upNext,
        string trackFormat,
        string offline,
        string tokenPrompt,
        string tokenApply,
        string tokenBad,
        string clearPlaylist,
        string clearConfirm,
        string openPlaylist,
        string playlists)
    {
        lock (_gate)
        {
            _upNext = string.IsNullOrEmpty(upNext) ? "Playlist" : upNext;
            _trackFormat = string.IsNullOrEmpty(trackFormat) ? "{0} Tracks" : trackFormat;
            _offline = string.IsNullOrEmpty(offline) ? "You're offline — Reconnect" : offline;
            _tokenPrompt = string.IsNullOrEmpty(tokenPrompt) ? "Enter the pairing code from Settings" : tokenPrompt;
            _tokenApply = string.IsNullOrEmpty(tokenApply) ? "Connect" : tokenApply;
            _tokenBad = string.IsNullOrEmpty(tokenBad)
                ? "That code is not active. Create a new pairing code."
                : tokenBad;
            _clearPlaylist = string.IsNullOrEmpty(clearPlaylist) ? "Clear playlist" : clearPlaylist;
            _clearConfirm = string.IsNullOrEmpty(clearConfirm) ? "Clear the playlist?" : clearConfirm;
            _openPlaylist = string.IsNullOrEmpty(openPlaylist) ? "Open playlist" : openPlaylist;
            _playlists = string.IsNullOrEmpty(playlists) ? "PLAYLISTS" : playlists;
        }
    }

    /// <inheritdoc />
    public string BeginPairPin()
    {
        lock (_gate)
        {
            if (_token.Length == 0)
                return string.Empty;

            _pairPin = RemoteCode.PairPin();
            _pairPinExpiresUtc = _utcNow().Add(RemoteCode.PairPinLifetime);
            _pairPinAttempts = 0;
            return _pairPin;
        }
    }

    /// <inheritdoc />
    public void ClearPairPin()
    {
        lock (_gate)
            ClearPairPinLocked();
    }

    /// <inheritdoc />
    public bool TryStartCaptive(string phoneUrl)
    {
        StopCaptive();
        if (string.IsNullOrWhiteSpace(phoneUrl))
            return false;

        List<string> addresses;
        lock (_gate)
            addresses = new List<string>(_addresses);

        if (addresses.Count == 0)
            return false;

        var opened = new List<TcpListener>();
        try
        {
            foreach (var address in addresses)
            {
                if (!IPAddress.TryParse(address, out var ip))
                    continue;

                var listener = new TcpListener(ip, 80);
                listener.Start();
                opened.Add(listener);
            }
        }
        catch (Exception)
        {
            foreach (var listener in opened)
                Close(listener);

            // Port 80 is often taken. The QR codes still work.
            return false;
        }

        if (opened.Count == 0)
            return false;

        var generation = Interlocked.Increment(ref _captiveGeneration);
        lock (_gate)
        {
            _captives.AddRange(opened);
            _captiveUrl = phoneUrl;
        }

        foreach (var listener in opened)
            _ = Task.Run(() => AcceptLoop(listener, generation, captive: true));

        return true;
    }

    private void StopCaptive()
    {
        Interlocked.Increment(ref _captiveGeneration);
        List<TcpListener> captives;
        lock (_gate)
        {
            captives = new List<TcpListener>(_captives);
            _captives.Clear();
            _captiveUrl = null;
        }

        foreach (var listener in captives)
            Close(listener);
    }

    private async Task AcceptLoop(TcpListener listener, int generation, bool captive)
    {
        try
        {
            while (Current(captive) == generation)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    break;
                }

                if (Current(captive) != generation)
                {
                    client.Dispose();
                    break;
                }

                _ = Task.Run(() =>
                {
                    try
                    {
                        using (client)
                        using (var stream = client.GetStream())
                        {
                            if (captive)
                                HandleCaptive(stream);
                            else
                                Handle(stream);
                        }
                    }
                    catch (Exception)
                    {
                        // The phone already went away.
                    }
                });
            }
        }
        finally
        {
            Close(listener);
        }
    }

    private int Current(bool captive) => captive ? Volatile.Read(ref _captiveGeneration) : Volatile.Read(ref _generation);

    private void Handle(NetworkStream stream)
    {
        if (!TryReadRequest(stream, out var method, out var target, out var body, out var cookieHeader))
        {
            WriteStatus(stream, 400, "text/plain", null, Array.Empty<byte>(), keepAlive: false);
            return;
        }

        var path = PathOf(target);
        var query = QueryOf(target);
        if (IsCaptivePath(path))
        {
            Refuse(stream);
            return;
        }

        // The page, favicon, and worker are public so the same address always opens the remote shell.
        if (method == "GET" && path == "/sw.js")
        {
            WriteServiceWorker(stream);
            return;
        }

        if (method == "GET" && (path == "/favicon.ico" || path == "/icon.ico"))
        {
            WriteFavicon(stream);
            return;
        }

        string token;
        lock (_gate)
            token = _token;

        if (method == "GET" && path == "/")
        {
            var fromQuery = QueryToken(query);
            WritePage(stream, setCookie: fromQuery is not null && TokenEquals(fromQuery, token) ? fromQuery : null);
            return;
        }

        if (method == "POST" && path == "/session")
        {
            WriteSession(stream, body, token);
            return;
        }

        if (!TokenAllowed(query, cookieHeader, token))
        {
            Refuse(stream);
            return;
        }

        if (method == "GET" && path == "/events")
        {
            WriteEvents(stream);
            return;
        }

        if (method == "POST" && path == "/command")
        {
            WriteCommand(stream, body);
            return;
        }

        Refuse(stream);
    }

    private void HandleCaptive(NetworkStream stream)
    {
        if (!TryReadRequest(stream, out _, out var target, out _, out _))
        {
            WriteStatus(stream, 400, "text/plain", null, Array.Empty<byte>(), keepAlive: false);
            return;
        }

        var path = PathOf(target);
        string? url;
        lock (_gate)
            url = _captiveUrl;

        if (url is null || !IsCaptivePath(path))
        {
            Refuse(stream);
            return;
        }

        var headers =
            "HTTP/1.1 302 Found\r\n" +
            "Location: " + url + "\r\n" +
            "Content-Length: 0\r\n" +
            "Connection: close\r\n\r\n";
        var bytes = Encoding.ASCII.GetBytes(headers);
        stream.Write(bytes, 0, bytes.Length);
    }

    private void WritePage(NetworkStream stream, string? setCookie)
    {
        string upNext;
        string tracks;
        string offline;
        string tokenPrompt;
        string tokenApply;
        string tokenBad;
        string clearPlaylist;
        string clearConfirm;
        string openPlaylist;
        string playlistsLabel;
        lock (_gate)
        {
            upNext = _upNext;
            tracks = _trackFormat;
            offline = _offline;
            tokenPrompt = _tokenPrompt;
            tokenApply = _tokenApply;
            tokenBad = _tokenBad;
            clearPlaylist = _clearPlaylist;
            clearConfirm = _clearConfirm;
            openPlaylist = _openPlaylist;
            playlistsLabel = _playlists;
        }

        // PublishTrimmed disables reflection serialization, so write the copy dictionary with Utf8JsonWriter.
        string copy;
        using (var buffer = new MemoryStream())
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteString("upNext", upNext);
                writer.WriteString("tracks", tracks);
                writer.WriteString("offline", offline);
                writer.WriteString("tokenPrompt", tokenPrompt);
                writer.WriteString("tokenApply", tokenApply);
                writer.WriteString("tokenBad", tokenBad);
                writer.WriteString("clearPlaylist", clearPlaylist);
                writer.WriteString("clearConfirm", clearConfirm);
                writer.WriteString("openPlaylist", openPlaylist);
                writer.WriteString("playlists", playlistsLabel);
                writer.WriteEndObject();
            }

            copy = Encoding.UTF8.GetString(buffer.ToArray());
        }
        var html = PageTemplate().Replace("__COPY__", copy, StringComparison.Ordinal);
        WriteStatus(
            stream,
            200,
            "text/html; charset=utf-8",
            setCookie is null ? null : TokenCookie + "=" + Uri.EscapeDataString(setCookie) + "; Path=/; SameSite=Strict",
            Encoding.UTF8.GetBytes(html),
            keepAlive: false);
    }

    private void WriteSession(NetworkStream stream, string body, string token)
    {
        var session = ReadSession(body);
        string? grant = null;
        if (session.Pin is not null)
        {
            lock (_gate)
                grant = RedeemPairPinLocked(session.Pin, token);
        }
        else if (session.Token is not null && TokenEquals(session.Token, token))
        {
            grant = token;
        }

        if (grant is null)
        {
            WriteStatus(stream, 403, "application/json", null, Encoding.UTF8.GetBytes("{\"ok\":false}"), keepAlive: false);
            return;
        }

        WriteStatus(
            stream,
            204,
            "text/plain",
            TokenCookie + "=" + Uri.EscapeDataString(grant) + "; Path=/; SameSite=Strict",
            Array.Empty<byte>(),
            keepAlive: false);
    }

    private string? RedeemPairPinLocked(string pin, string token)
    {
        if (_pairPin.Length == 0 || token.Length == 0)
            return null;

        if (_utcNow() >= _pairPinExpiresUtc)
        {
            ClearPairPinLocked();
            return null;
        }

        if (!TokenEquals(pin, _pairPin))
        {
            _pairPinAttempts++;
            if (_pairPinAttempts >= RemoteCode.PairPinMaxAttempts)
                ClearPairPinLocked();

            return null;
        }

        ClearPairPinLocked();
        return token;
    }

    private void ClearPairPinLocked()
    {
        _pairPin = string.Empty;
        _pairPinExpiresUtc = default;
        _pairPinAttempts = 0;
    }

    private static void WriteServiceWorker(NetworkStream stream)
    {
        // Cache the phone document so a refresh with no host can still show the offline banner.
        const string script =
            "self.addEventListener('install',function(e){self.skipWaiting();});" +
            "self.addEventListener('activate',function(e){e.waitUntil(self.clients.claim());});" +
            "self.addEventListener('fetch',function(e){" +
            "var u=new URL(e.request.url);" +
            "if(u.pathname!=='/'||e.request.method!=='GET')return;" +
            "e.respondWith(fetch(e.request).then(function(r){" +
            "var c=r.clone();caches.open('adoracion-remote').then(function(cache){cache.put(e.request,c);});" +
            "return r;}).catch(function(){return caches.match(e.request);}));" +
            "});";
        WriteStatus(stream, 200, "application/javascript; charset=utf-8", null, Encoding.UTF8.GetBytes(script), keepAlive: false);
    }

    private void WriteFavicon(NetworkStream stream)
    {
        var bytes = FaviconBytes();
        WriteStatus(stream, 200, "image/x-icon", null, bytes, keepAlive: false);
    }

    private byte[] FaviconBytes()
    {
        var cached = _favicon;
        if (cached is not null)
            return cached;

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(FaviconResource);
        if (stream is null)
            return _favicon = Array.Empty<byte>();

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return _favicon = memory.ToArray();
    }

    private void WriteEvents(NetworkStream stream)
    {
        var header = Encoding.ASCII.GetBytes(
            "HTTP/1.1 200 OK\r\n" +
            "Content-Type: text/event-stream\r\n" +
            "Cache-Control: no-cache\r\n" +
            "Connection: keep-alive\r\n\r\n");
        stream.Write(header, 0, header.Length);
        stream.Flush();

        byte[]? pending = null;
        lock (_gate)
        {
            _events.Add(stream);
            if (_snapshot is not null)
                pending = Encoding.UTF8.GetBytes("data: " + _snapshot.Merge(null).ToJson() + "\n\n");
        }

        if (pending is null)
        {
            // Keep this connection open for Publish. The accept task owns the client until Stop.
            HoldEvents(stream);
            return;
        }

        try
        {
            stream.Write(pending, 0, pending.Length);
            stream.Flush();
            HoldEvents(stream);
        }
        catch (Exception)
        {
            Drop(stream);
        }
    }

    private void HoldEvents(NetworkStream stream)
    {
        try
        {
            // Block until the phone disconnects or Stop closes the socket.
            var buffer = new byte[1];
            while (true)
            {
                var read = stream.Read(buffer, 0, 1);
                if (read <= 0)
                    break;
            }
        }
        catch (Exception)
        {
            // The phone closed the event stream.
        }
        finally
        {
            Drop(stream);
        }
    }

    private void WriteCommand(NetworkStream stream, string body)
    {
        var command = RemoteCommandReader.Read(body);
        // Answer first so a slow transport update cannot make the phone think the host is down.
        WriteStatus(stream, 204, "text/plain", null, Array.Empty<byte>(), keepAlive: false);
        if (command is not null)
            CommandReceived?.Invoke(this, command);
    }

    private string PageTemplate()
    {
        var cached = _page;
        if (cached is not null)
            return cached;

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PageResource);
        if (stream is null)
            return "<!DOCTYPE html><html><body>Adoracion</body></html>";

        using var reader = new StreamReader(stream, Encoding.UTF8);
        cached = reader.ReadToEnd();
        _page = cached;
        return cached;
    }

    private static bool TryReadRequest(
        NetworkStream stream,
        out string method,
        out string target,
        out string body,
        out string cookieHeader)
    {
        method = string.Empty;
        target = string.Empty;
        body = string.Empty;
        cookieHeader = string.Empty;
        // Bound only the request parse. The event stream must not time out while the phone stays connected.
        stream.ReadTimeout = 5000;
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            var requestLine = reader.ReadLine();
            if (string.IsNullOrEmpty(requestLine))
                return false;

            var parts = requestLine.Split(' ');
            if (parts.Length < 2)
                return false;

            method = parts[0].ToUpperInvariant();
            target = parts[1];
            var contentLength = 0;
            while (true)
            {
                var line = reader.ReadLine();
                if (line is null)
                    return false;
                if (line.Length == 0)
                    break;

                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(line.AsSpan(15).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var length))
                    contentLength = Math.Clamp(length, 0, 8192);
                else if (line.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase))
                    cookieHeader = line[7..].Trim();
            }

            if (contentLength <= 0)
                return true;

            var buffer = new char[contentLength];
            var read = 0;
            while (read < contentLength)
            {
                var next = reader.Read(buffer, read, contentLength - read);
                if (next <= 0)
                    break;

                read += next;
            }

            body = new string(buffer, 0, read);
            return true;
        }
        finally
        {
            stream.ReadTimeout = Timeout.Infinite;
        }
    }

    private static string PathOf(string target)
    {
        var query = target.IndexOf('?', StringComparison.Ordinal);
        var path = query < 0 ? target : target[..query];
        return string.IsNullOrEmpty(path) ? "/" : path;
    }

    private static string QueryOf(string target)
    {
        var query = target.IndexOf('?', StringComparison.Ordinal);
        return query < 0 ? string.Empty : target[(query + 1)..];
    }

    private static bool TokenAllowed(string query, string cookieHeader, string token)
    {
        if (token.Length == 0)
            return false;

        var fromQuery = QueryToken(query);
        if (fromQuery is not null && TokenEquals(fromQuery, token))
            return true;

        var fromCookie = CookieToken(cookieHeader);
        return fromCookie is not null && TokenEquals(fromCookie, token);
    }

    private static string? QueryToken(string query)
    {
        if (query.Length == 0)
            return null;

        foreach (var part in query.Split('&'))
        {
            var split = part.Split('=', 2);
            if (split.Length == 2 && string.Equals(split[0], "k", StringComparison.Ordinal))
                return Uri.UnescapeDataString(split[1]);
        }

        return null;
    }

    private static string? CookieToken(string cookieHeader)
    {
        if (cookieHeader.Length == 0)
            return null;

        foreach (var part in cookieHeader.Split(';'))
        {
            var split = part.Trim().Split('=', 2);
            if (split.Length == 2 && string.Equals(split[0], TokenCookie, StringComparison.Ordinal))
                return Uri.UnescapeDataString(split[1]);
        }

        return null;
    }

    private static (string? Token, string? Pin) ReadSession(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return (null, null);

        try
        {
            using var document = JsonDocument.Parse(body);
            string? token = null;
            string? pin = null;
            if (document.RootElement.TryGetProperty("k", out var tokenValue))
                token = tokenValue.GetString();
            if (document.RootElement.TryGetProperty("pin", out var pinValue))
                pin = pinValue.GetString();

            return (token, pin);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static bool TokenEquals(string offered, string token) =>
        string.Equals(offered, token, StringComparison.Ordinal);

    private static bool IsCaptivePath(string path)
    {
        foreach (var candidate in CaptivePaths)
        {
            if (string.Equals(path, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static List<string> ListenAddresses(IReadOnlyList<string> listenAddresses)
    {
        var addresses = new List<string>();
        foreach (var address in listenAddresses)
        {
            if (!RemoteCode.IsListenAddress(address) || addresses.Contains(address))
                continue;

            addresses.Add(address);
        }

        return addresses;
    }

    private static void Refuse(NetworkStream stream) =>
        WriteStatus(stream, 404, "text/plain", null, Array.Empty<byte>(), keepAlive: false);

    private static void WriteStatus(
        NetworkStream stream,
        int status,
        string contentType,
        string? setCookie,
        byte[] body,
        bool keepAlive)
    {
        var reason = status switch
        {
            200 => "OK",
            204 => "No Content",
            302 => "Found",
            400 => "Bad Request",
            403 => "Forbidden",
            404 => "Not Found",
            _ => "Error"
        };
        var header =
            "HTTP/1.1 " + status.ToString(CultureInfo.InvariantCulture) + " " + reason + "\r\n" +
            "Content-Type: " + contentType + "\r\n" +
            "Content-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\n" +
            (string.IsNullOrEmpty(setCookie) ? string.Empty : "Set-Cookie: " + setCookie + "\r\n") +
            "Connection: " + (keepAlive ? "keep-alive" : "close") + "\r\n\r\n";
        var preamble = Encoding.ASCII.GetBytes(header);
        stream.Write(preamble, 0, preamble.Length);
        if (body.Length > 0)
            stream.Write(body, 0, body.Length);
        stream.Flush();
    }

    private void SendLoop()
    {
        try
        {
            while (true)
            {
                RemoteSnapshot? snapshot;
                List<NetworkStream> streams;
                lock (_gate)
                {
                    snapshot = _pending;
                    _pending = null;
                    streams = new List<NetworkStream>(_events);
                }

                if (snapshot is null)
                    return;

                var bytes = Encoding.UTF8.GetBytes("data: " + snapshot.ToJson() + "\n\n");
                foreach (var stream in streams)
                {
                    try
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                    catch (Exception)
                    {
                        Drop(stream);
                    }
                }
            }
        }
        finally
        {
            Volatile.Write(ref _sending, 0);
            lock (_gate)
            {
                if (_pending is not null && Interlocked.CompareExchange(ref _sending, 1, 0) == 0)
                    _ = Task.Run(SendLoop);
            }
        }
    }

    private void Drop(NetworkStream stream)
    {
        lock (_gate)
            _events.Remove(stream);

        Close(stream);
    }

    private static void Close(TcpListener? listener)
    {
        if (listener is null)
            return;

        try
        {
            listener.Stop();
        }
        catch (Exception)
        {
            // Closing a listener that already stopped is the end of the request loop.
        }
    }

    private static void Close(NetworkStream stream)
    {
        try
        {
            stream.Dispose();
        }
        catch (Exception)
        {
            // The phone closed the event stream.
        }
    }
}
