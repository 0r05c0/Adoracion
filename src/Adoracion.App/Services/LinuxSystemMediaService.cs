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
using System.Linq;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Publishes the session on the MPRIS well-known name.
/// A missing bus or a name that is already taken leaves the integration off.
/// </summary>
public sealed class LinuxSystemMediaService : ISystemMediaService
{
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";

    private static readonly SystemMediaSnapshot Cleared = new(
        SystemPlaybackState.Stopped,
        string.Empty,
        0,
        0,
        canPlay: false,
        canPause: false,
        canStop: false,
        canGoNext: false,
        canGoPrevious: false,
        canSeek: false);

    private readonly object _gate = new();
    private readonly string? _address;
    private DBusConnection? _connection;
    private SystemMediaSnapshot _snapshot = Cleared;
    private SystemMediaSnapshot? _emitted;
    private bool _controlling;
    private bool _emittedControl;
    private bool _rootEmitted;
    private int _started;

    /// <summary>
    /// Connects to the session bus when the first snapshot is published.
    /// </summary>
    public LinuxSystemMediaService()
        : this(DBusAddress.Session)
    {
    }

    /// <summary>
    /// Uses <paramref name="address"/> instead of the session bus. A null address leaves the integration off.
    /// </summary>
    /// <param name="address">The bus address, or null when there is no session bus.</param>
    internal LinuxSystemMediaService(string? address) => _address = address;

    /// <inheritdoc />
    public event EventHandler<SystemMediaCommand>? CommandRequested;

    /// <inheritdoc />
    public void Publish(SystemMediaSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate)
        {
            _snapshot = snapshot;
            _controlling = true;
            EnsureStarted();
            EmitLocked();
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_gate)
        {
            _snapshot = Cleared;
            _controlling = false;
            EmitLocked();
        }
    }

    private void EnsureStarted()
    {
        if (System.Threading.Interlocked.Exchange(ref _started, 1) != 0)
            return;

        if (string.IsNullOrEmpty(_address))
            return;

        _ = StartAsync(_address);
    }

    private async Task StartAsync(string address)
    {
        DBusConnection? connection = null;
        try
        {
            connection = new DBusConnection(address);
            await connection.ConnectAsync().ConfigureAwait(false);
            connection.AddMethodHandler(new MprisPlayer(this));
            var owned = await connection.TryRequestNameAsync(MprisMap.BusName, RequestNameOptions.None).ConfigureAwait(false);
            if (!owned)
            {
                connection.Dispose();
                return;
            }

            lock (_gate)
            {
                _connection = connection;
                connection = null;
                EmitLocked();
            }
        }
        catch (Exception)
        {
            // A missing bus or a taken name leaves this instance off. Playback continues.
            connection?.Dispose();
        }
    }

    private void EmitLocked()
    {
        var connection = _connection;
        if (connection is null)
            return;

        if (!_rootEmitted)
        {
            SendProperties(connection, MprisMap.RootInterface, RootProperties());
            _rootEmitted = true;
        }

        var next = PlayerProperties(_snapshot, _controlling);
        if (_emitted is null)
        {
            SendProperties(connection, MprisMap.PlayerInterface, next);
        }
        else
        {
            var changed = new Dictionary<string, VariantValue>();
            Keep(changed, next, "PlaybackStatus", _emitted.State != _snapshot.State);
            Keep(changed, next, "Rate", MprisMap.Rate(_emitted.State) != MprisMap.Rate(_snapshot.State));
            Keep(changed, next, "Position", _emitted.PositionMs != _snapshot.PositionMs);
            Keep(changed, next, "Volume", _emitted.Volume != _snapshot.Volume);
            Keep(changed, next, "CanPlay", _emitted.CanPlay != _snapshot.CanPlay);
            Keep(changed, next, "CanPause", _emitted.CanPause != _snapshot.CanPause);
            Keep(changed, next, "CanGoNext", _emitted.CanGoNext != _snapshot.CanGoNext);
            Keep(changed, next, "CanGoPrevious", _emitted.CanGoPrevious != _snapshot.CanGoPrevious);
            Keep(changed, next, "CanSeek", _emitted.CanSeek != _snapshot.CanSeek);
            Keep(changed, next, "CanControl", _emittedControl != _controlling);
            if (MetadataChanged(_emitted, _snapshot))
                changed["Metadata"] = next["Metadata"];

            SendProperties(connection, MprisMap.PlayerInterface, changed);
        }

        _emitted = _snapshot;
        _emittedControl = _controlling;
    }

    private static void Keep(
        Dictionary<string, VariantValue> changed,
        Dictionary<string, VariantValue> next,
        string key,
        bool different)
    {
        if (different)
            changed[key] = next[key];
    }

    private static bool MetadataChanged(SystemMediaSnapshot left, SystemMediaSnapshot right) =>
        left.Title != right.Title
        || left.Artist != right.Artist
        || left.Album != right.Album
        || left.ArtPath != right.ArtPath
        || left.DurationMs != right.DurationMs
        || left.TrackIndex != right.TrackIndex;

    private void Raise(SystemMediaCommand command) => CommandRequested?.Invoke(this, command);

    private void SeekBy(long offsetMicroseconds)
    {
        SystemMediaCommand command;
        lock (_gate)
        {
            var position = MprisMap.SeekMilliseconds(_snapshot.PositionMs, offsetMicroseconds, _snapshot.DurationMs);
            command = new SystemMediaCommand(SystemMediaCommandKind.Seek, position);
        }

        Raise(command);
        EmitSeek(MprisMap.Microseconds(command.PositionMs));
    }

    private void SetPosition(string track, long positionMicroseconds)
    {
        SystemMediaCommand? command;
        lock (_gate)
        {
            if (!string.Equals(track, MprisMap.TrackPath(_snapshot.TrackIndex), StringComparison.Ordinal))
                return;

            var position = positionMicroseconds / 1000;
            if (position < 0)
                position = 0;
            if (_snapshot.DurationMs > 0 && position > _snapshot.DurationMs)
                position = _snapshot.DurationMs;

            command = new SystemMediaCommand(SystemMediaCommandKind.Seek, position);
        }

        Raise(command);
        EmitSeek(MprisMap.Microseconds(command.PositionMs));
    }

    private void EmitSeek(long positionMicroseconds)
    {
        DBusConnection? connection;
        lock (_gate)
            connection = _connection;

        if (connection is null)
            return;

        using var writer = connection.GetMessageWriter();
        writer.WriteSignalHeader(null, MprisMap.ObjectPath, MprisMap.PlayerInterface, "Seek", "x");
        writer.WriteInt64(positionMicroseconds);
        connection.TrySendMessage(writer.CreateMessage());
    }

    private Dictionary<string, VariantValue> RootProperties()
    {
        var mimes = MprisMap.MimeTypes.ToArray();
        var properties = new Dictionary<string, VariantValue>
        {
            ["CanQuit"] = VariantValue.Bool(MprisMap.CanQuit),
            ["CanRaise"] = VariantValue.Bool(MprisMap.CanRaise),
            ["HasTrackList"] = VariantValue.Bool(false),
            ["Identity"] = VariantValue.String("Adoracion"),
            ["SupportedUriSchemes"] = VariantValue.Array(new[] { "file" }),
            ["SupportedMimeTypes"] = VariantValue.Array(mimes)
        };
        var desktop = MprisMap.DesktopEntry(Environment.GetEnvironmentVariable("FLATPAK_ID"));
        if (desktop is not null)
            properties["DesktopEntry"] = VariantValue.String(desktop);

        return properties;
    }

    private static Dictionary<string, VariantValue> PlayerProperties(SystemMediaSnapshot snapshot, bool controlling)
    {
        var metadata = new Dict<string, VariantValue>
        {
            ["mpris:trackid"] = VariantValue.ObjectPath(MprisMap.TrackPath(snapshot.TrackIndex)),
            ["mpris:length"] = VariantValue.Int64(MprisMap.Microseconds(snapshot.DurationMs)),
            ["xesam:title"] = VariantValue.String(snapshot.Title),
            ["xesam:artist"] = VariantValue.Array(MprisMap.Artists(snapshot.Artist))
        };
        if (!string.IsNullOrEmpty(snapshot.Album))
            metadata["xesam:album"] = VariantValue.String(snapshot.Album);

        var art = MprisMap.ArtUrl(snapshot.ArtPath);
        if (art is not null)
            metadata["mpris:artUrl"] = VariantValue.String(art);

        return new Dictionary<string, VariantValue>
        {
            ["PlaybackStatus"] = VariantValue.String(MprisMap.PlaybackStatus(snapshot.State)),
            ["Rate"] = VariantValue.Double(MprisMap.Rate(snapshot.State)),
            ["MinimumRate"] = VariantValue.Double(1),
            ["MaximumRate"] = VariantValue.Double(1),
            ["Volume"] = VariantValue.Double(MprisMap.VolumeFraction(snapshot.Volume)),
            ["Position"] = VariantValue.Int64(MprisMap.Microseconds(snapshot.PositionMs)),
            ["Metadata"] = metadata,
            ["CanGoNext"] = VariantValue.Bool(snapshot.CanGoNext),
            ["CanGoPrevious"] = VariantValue.Bool(snapshot.CanGoPrevious),
            ["CanPlay"] = VariantValue.Bool(snapshot.CanPlay),
            ["CanPause"] = VariantValue.Bool(snapshot.CanPause),
            ["CanSeek"] = VariantValue.Bool(snapshot.CanSeek),
            ["CanControl"] = VariantValue.Bool(controlling)
        };
    }

    private static void SendProperties(DBusConnection connection, string interfaceName, Dictionary<string, VariantValue> changed)
    {
        if (changed.Count == 0)
            return;

        using var writer = connection.GetMessageWriter();
        writer.WriteSignalHeader(null, MprisMap.ObjectPath, PropertiesInterface, "PropertiesChanged", "sa{sv}as");
        writer.WriteString(interfaceName);
        writer.WriteDictionary(changed);
        writer.WriteArray(Array.Empty<string>());
        connection.TrySendMessage(writer.CreateMessage());
    }

    private sealed class MprisPlayer : IPathMethodHandler
    {
        private static readonly ReadOnlyMemory<byte> RootXml = System.Text.Encoding.UTF8.GetBytes(
            "<interface name=\"" + MprisMap.RootInterface + "\">" +
            "<method name=\"Raise\"/>" +
            "<method name=\"Quit\"/>" +
            "<property name=\"CanQuit\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanRaise\" type=\"b\" access=\"read\"/>" +
            "<property name=\"HasTrackList\" type=\"b\" access=\"read\"/>" +
            "<property name=\"Identity\" type=\"s\" access=\"read\"/>" +
            "<property name=\"DesktopEntry\" type=\"s\" access=\"read\"/>" +
            "<property name=\"SupportedUriSchemes\" type=\"as\" access=\"read\"/>" +
            "<property name=\"SupportedMimeTypes\" type=\"as\" access=\"read\"/>" +
            "</interface>");

        private static readonly ReadOnlyMemory<byte> PlayerXml = System.Text.Encoding.UTF8.GetBytes(
            "<interface name=\"" + MprisMap.PlayerInterface + "\">" +
            "<method name=\"Next\"/>" +
            "<method name=\"Previous\"/>" +
            "<method name=\"Pause\"/>" +
            "<method name=\"PlayPause\"/>" +
            "<method name=\"Stop\"/>" +
            "<method name=\"Play\"/>" +
            "<method name=\"Seek\"><arg direction=\"in\" type=\"x\" name=\"Offset\"/></method>" +
            "<method name=\"SetPosition\">" +
            "<arg direction=\"in\" type=\"o\" name=\"TrackId\"/>" +
            "<arg direction=\"in\" type=\"x\" name=\"Position\"/>" +
            "</method>" +
            "<signal name=\"Seek\"><arg type=\"x\" name=\"Position\"/></signal>" +
            "<property name=\"PlaybackStatus\" type=\"s\" access=\"read\"/>" +
            "<property name=\"Rate\" type=\"d\" access=\"read\"/>" +
            "<property name=\"MinimumRate\" type=\"d\" access=\"read\"/>" +
            "<property name=\"MaximumRate\" type=\"d\" access=\"read\"/>" +
            "<property name=\"Volume\" type=\"d\" access=\"readwrite\"/>" +
            "<property name=\"Position\" type=\"x\" access=\"read\"/>" +
            "<property name=\"Metadata\" type=\"a{sv}\" access=\"read\"/>" +
            "<property name=\"CanGoNext\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanGoPrevious\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanPlay\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanPause\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanSeek\" type=\"b\" access=\"read\"/>" +
            "<property name=\"CanControl\" type=\"b\" access=\"read\"/>" +
            "</interface>");

        private readonly LinuxSystemMediaService _service;

        public MprisPlayer(LinuxSystemMediaService service) => _service = service;

        public string Path => MprisMap.ObjectPath;

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            try
            {
                if (context.IsDBusIntrospectRequest)
                {
                    context.ReplyIntrospectXml([RootXml, PlayerXml], Array.Empty<string>());
                    return default;
                }

                if (context.IsPropertiesInterfaceRequest)
                {
                    HandleProperties(context);
                    return default;
                }

                HandleMember(context);
            }
            catch (Exception)
            {
                if (!context.ReplySent)
                    context.ReplyError("org.freedesktop.DBus.Error.Failed", "The request could not be handled.");
            }

            return default;
        }

        private void HandleMember(MethodContext context)
        {
            var request = context.Request;
            var member = request.MemberAsString ?? string.Empty;
            var interfaceName = request.InterfaceAsString;
            if (interfaceName is not null
                && interfaceName.Length > 0
                && interfaceName != MprisMap.RootInterface
                && interfaceName != MprisMap.PlayerInterface
                && interfaceName != "org.freedesktop.DBus.Peer")
            {
                context.ReplyUnknownMethodError();
                return;
            }

            if (member is "Quit" or "Raise" or "Ping")
            {
                ReplyEmpty(context);
                return;
            }

            if (member == "Seek")
            {
                var offset = request.GetBodyReader().ReadInt64();
                _service.SeekBy(offset);
                ReplyEmpty(context);
                return;
            }

            if (member == "SetPosition")
            {
                var reader = request.GetBodyReader();
                var track = reader.ReadObjectPathAsString();
                var position = reader.ReadInt64();
                _service.SetPosition(track, position);
                ReplyEmpty(context);
                return;
            }

            var command = MprisMap.Command(member);
            if (command is null)
            {
                context.ReplyUnknownMethodError();
                return;
            }

            _service.Raise(command);
            ReplyEmpty(context);
        }

        private void HandleProperties(MethodContext context)
        {
            var request = context.Request;
            var member = request.MemberAsString;
            if (member == "Get")
            {
                var reader = request.GetBodyReader();
                var interfaceName = reader.ReadString();
                var property = reader.ReadString();
                if (!TryGet(interfaceName, property, out var value))
                {
                    context.ReplyError("org.freedesktop.DBus.Error.UnknownProperty", property);
                    return;
                }

                using var writer = context.CreateReplyWriter("v");
                writer.WriteVariant(value);
                context.Reply(writer.CreateMessage());
                return;
            }

            if (member == "Set")
            {
                var reader = request.GetBodyReader();
                reader.ReadString();
                var property = reader.ReadString();
                reader.ReadVariantValue();
                // Volume is reported and a write is ignored. This story does not add a volume command.
                if (property == "Volume")
                {
                    ReplyEmpty(context);
                    return;
                }

                context.ReplyError("org.freedesktop.DBus.Error.PropertyReadOnly", property);
                return;
            }

            if (member == "GetAll")
            {
                var interfaceName = request.GetBodyReader().ReadString();
                var properties = Properties(interfaceName);
                if (properties is null)
                {
                    context.ReplyError("org.freedesktop.DBus.Error.UnknownInterface", interfaceName);
                    return;
                }

                using var writer = context.CreateReplyWriter("a{sv}");
                writer.WriteDictionary(properties);
                context.Reply(writer.CreateMessage());
                return;
            }

            context.ReplyUnknownMethodError();
        }

        private bool TryGet(string interfaceName, string property, out VariantValue value)
        {
            var properties = Properties(interfaceName);
            if (properties is not null && properties.TryGetValue(property, out value))
                return true;

            value = default;
            return false;
        }

        private Dictionary<string, VariantValue>? Properties(string interfaceName)
        {
            lock (_service._gate)
            {
                if (interfaceName == MprisMap.RootInterface)
                    return _service.RootProperties();

                if (interfaceName == MprisMap.PlayerInterface)
                    return PlayerProperties(_service._snapshot, _service._controlling);

                return null;
            }
        }

        private static void ReplyEmpty(MethodContext context)
        {
            using var writer = context.CreateReplyWriter(null);
            context.Reply(writer.CreateMessage());
        }
    }
}
