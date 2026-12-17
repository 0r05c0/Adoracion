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
/// Serves the phone page on loopback and private IPv4. One <see cref="HttpListener"/> lives here.
/// A request without the token is refused. The token is not logged.
/// </summary>
public sealed class RemoteControlHost : IRemoteControlHost
{
    private const string PageResource = "Adoracion.App.Remote.phone.html";
    private static readonly string[] CaptivePaths =
    [
        "/generate_204",
        "/gen_204",
        "/hotspot-detect.html",
        "/connecttest.txt",
        "/ncsi.txt"
    ];

    private readonly object _gate = new();
    private readonly List<Stream> _events = new();
    private HttpListener? _listener;
    private HttpListener? _captive;
    private int _generation;
    private int _captiveGeneration;
    private string _token = string.Empty;
    private string _upNext = "UP NEXT";
    private string _trackFormat = "{0} Tracks";
    private string? _page;
    private RemoteSnapshot? _snapshot;
    private List<string> _addresses = new();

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

        // An excluded Windows port refuses a socket. Reserving it with http.sys would not help.
        if (OperatingSystem.IsWindows() && !LoopbackCanBind(port))
            return RemoteListenResult.Failed("Windows is using this port. Choose another.");

        var reserved = false;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var listener = new HttpListener();
            try
            {
                foreach (var address in addresses)
                    listener.Prefixes.Add("http://" + address + ":" + port.ToString() + "/");

                listener.Start();
                var generation = Interlocked.Increment(ref _generation);
                lock (_gate)
                {
                    _listener = listener;
                    _token = token;
                    _addresses = addresses;
                }

                _ = Task.Run(() => AcceptLoop(listener, generation, captive: false));
                return RemoteListenResult.Ok();
            }
            catch (Exception ex)
            {
                try
                {
                    listener.Close();
                }
                catch (Exception)
                {
                    // The failed listener has nothing left to close.
                }

                if (!reserved && WindowsUrlReservation.IsAccessDenied(ex) && WindowsUrlReservation.TryAdd(port))
                {
                    reserved = true;
                    continue;
                }

                var message = string.IsNullOrWhiteSpace(ex.Message) ? "The remote could not listen." : ex.Message;
                return RemoteListenResult.Failed(message);
            }
        }

        return RemoteListenResult.Failed("The remote could not listen.");
    }

    private static bool LoopbackCanBind(int port)
    {
        TcpListener? tcp = null;
        try
        {
            tcp = new TcpListener(IPAddress.Loopback, port);
            tcp.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        finally
        {
            try
            {
                tcp?.Stop();
            }
            catch (Exception)
            {
                // The probe is finished. The phone listener binds next.
            }
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        Interlocked.Increment(ref _generation);
        Interlocked.Increment(ref _captiveGeneration);
        HttpListener? listener;
        HttpListener? captive;
        List<Stream> streams;
        lock (_gate)
        {
            listener = _listener;
            _listener = null;
            captive = _captive;
            _captive = null;
            _token = string.Empty;
            streams = new List<Stream>(_events);
            _events.Clear();
        }

        Close(listener);
        Close(captive);
        foreach (var stream in streams)
            Close(stream);
    }

    /// <inheritdoc />
    public void Publish(RemoteSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var bytes = Encoding.UTF8.GetBytes("data: " + snapshot.ToJson() + "\n\n");
        List<Stream> streams;
        lock (_gate)
        {
            _snapshot = snapshot;
            streams = new List<Stream>(_events);
        }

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

    /// <inheritdoc />
    public void SetPage(string upNext, string trackFormat)
    {
        lock (_gate)
        {
            _upNext = string.IsNullOrEmpty(upNext) ? "UP NEXT" : upNext;
            _trackFormat = string.IsNullOrEmpty(trackFormat) ? "{0} Tracks" : trackFormat;
        }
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

        var listener = new HttpListener();
        try
        {
            foreach (var address in addresses)
                listener.Prefixes.Add("http://" + address + ":80/");

            listener.Start();
        }
        catch (Exception)
        {
            try
            {
                listener.Close();
            }
            catch (Exception)
            {
                // Port 80 is often taken. The QR codes still work.
            }

            return false;
        }

        var generation = Interlocked.Increment(ref _captiveGeneration);
        lock (_gate)
        {
            _captive = listener;
            _captiveUrl = phoneUrl;
        }

        _ = Task.Run(() => AcceptLoop(listener, generation, captive: true));
        return true;
    }

    private string? _captiveUrl;

    private void StopCaptive()
    {
        Interlocked.Increment(ref _captiveGeneration);
        HttpListener? captive;
        lock (_gate)
        {
            captive = _captive;
            _captive = null;
            _captiveUrl = null;
        }

        Close(captive);
    }

    private async Task AcceptLoop(HttpListener listener, int generation, bool captive)
    {
        try
        {
            while (Current(captive) == generation)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    break;
                }

                if (Current(captive) != generation)
                    break;

                _ = Task.Run(() =>
                {
                    try
                    {
                        if (captive)
                            HandleCaptive(context);
                        else
                            Handle(context);
                    }
                    catch (Exception)
                    {
                        try
                        {
                            context.Response.StatusCode = 500;
                            context.Response.Close();
                        }
                        catch (Exception)
                        {
                            // The phone already went away.
                        }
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

    private void Handle(HttpListenerContext context)
    {
        var path = context.Request.Url?.AbsolutePath ?? "/";
        if (IsCaptivePath(path))
        {
            Refuse(context);
            return;
        }

        string token;
        lock (_gate)
            token = _token;

        if (!TokenMatches(context.Request, token))
        {
            Refuse(context);
            return;
        }

        if (context.Request.HttpMethod == "GET" && path == "/")
        {
            WritePage(context);
            return;
        }

        if (context.Request.HttpMethod == "GET" && path == "/events")
        {
            WriteEvents(context);
            return;
        }

        if (context.Request.HttpMethod == "POST" && path == "/command")
        {
            WriteCommand(context);
            return;
        }

        Refuse(context);
    }

    private void HandleCaptive(HttpListenerContext context)
    {
        var path = context.Request.Url?.AbsolutePath ?? "/";
        string? url;
        lock (_gate)
            url = _captiveUrl;

        if (url is null || !IsCaptivePath(path))
        {
            Refuse(context);
            return;
        }

        context.Response.StatusCode = 302;
        context.Response.RedirectLocation = url;
        context.Response.Close();
    }

    private void WritePage(HttpListenerContext context)
    {
        string upNext;
        string tracks;
        lock (_gate)
        {
            upNext = _upNext;
            tracks = _trackFormat;
        }

        var html = PageTemplate()
            .Replace("__UP_NEXT__", JsonSerializer.Serialize(upNext), StringComparison.Ordinal)
            .Replace("__TRACKS__", JsonSerializer.Serialize(tracks), StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }

    private void WriteEvents(HttpListenerContext context)
    {
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/event-stream";
        context.Response.Headers["Cache-Control"] = "no-cache";
        context.Response.SendChunked = true;
        var stream = context.Response.OutputStream;
        byte[]? pending = null;
        lock (_gate)
        {
            _events.Add(stream);
            if (_snapshot is not null)
                pending = Encoding.UTF8.GetBytes("data: " + _snapshot.ToJson() + "\n\n");
        }

        if (pending is null)
            return;

        try
        {
            stream.Write(pending, 0, pending.Length);
            stream.Flush();
        }
        catch (Exception)
        {
            Drop(stream);
        }
    }

    private void WriteCommand(HttpListenerContext context)
    {
        string body;
        using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true))
        {
            var buffer = new char[8192];
            var read = reader.Read(buffer, 0, buffer.Length);
            body = read <= 0 ? string.Empty : new string(buffer, 0, read);
        }

        var command = RemoteCommandReader.Read(body);
        if (command is not null)
            CommandReceived?.Invoke(this, command);

        context.Response.StatusCode = 204;
        context.Response.ContentLength64 = 0;
        context.Response.Close();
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

    private static bool TokenMatches(HttpListenerRequest request, string token)
    {
        if (token.Length == 0)
            return false;

        var query = request.Url?.Query;
        if (string.IsNullOrEmpty(query) || query.Length < 3)
            return false;

        var parts = query.TrimStart('?').Split('&');
        foreach (var part in parts)
        {
            var split = part.Split('=', 2);
            if (split.Length == 2
                && string.Equals(split[0], "k", StringComparison.Ordinal)
                && string.Equals(Uri.UnescapeDataString(split[1]), token, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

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

    private static void Refuse(HttpListenerContext context)
    {
        context.Response.StatusCode = 404;
        context.Response.ContentLength64 = 0;
        context.Response.Close();
    }

    private void Drop(Stream stream)
    {
        lock (_gate)
            _events.Remove(stream);

        Close(stream);
    }

    private static void Close(HttpListener? listener)
    {
        if (listener is null)
            return;

        try
        {
            listener.Close();
        }
        catch (Exception)
        {
            // Closing a listener that already stopped is the end of the request loop.
        }
    }

    private static void Close(Stream stream)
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
