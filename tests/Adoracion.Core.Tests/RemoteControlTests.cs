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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Remote;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The phone remote. Tests listen on loopback only. They do not open a window, a radio, or a media engine.
/// </summary>
public class RemoteControlTests
{
    /// <summary>
    /// A token avoids look-alike characters. A port outside 1–65535 becomes 8765. Public addresses are not listen addresses.
    /// </summary>
    [Fact]
    public void Codes_and_listen_addresses_follow_the_rules()
    {
        var random = new Random(7);
        var token = RemoteCode.Token(random);
        var passphrase = RemoteCode.Passphrase(new Random(7));

        Assert.Equal(8, token.Length);
        Assert.Equal(10, passphrase.Length);
        Assert.Matches(@"^\d{6}$", RemoteCode.PairPin(random));
        Assert.Equal(TimeSpan.FromSeconds(30), RemoteCode.PairPinLifetime);
        Assert.Equal(5, RemoteCode.PairPinMaxAttempts);
        Assert.All(token, character => Assert.Contains(character, RemoteCode.Alphabet));
        Assert.All(passphrase, character => Assert.Contains(character, RemoteCode.Alphabet));
        Assert.DoesNotContain('0', RemoteCode.Alphabet);
        Assert.DoesNotContain('O', RemoteCode.Alphabet);
        Assert.DoesNotContain('1', RemoteCode.Alphabet);
        Assert.DoesNotContain('l', RemoteCode.Alphabet);
        Assert.DoesNotContain('I', RemoteCode.Alphabet);
        Assert.Matches(@"^DIRECT-Adoracion-\d{4}$", RemoteCode.Ssid(new Random(3)));
        Assert.Equal("WIFI:T:WPA;S:Net;P:secret;;", RemoteCode.WifiPayload("Net", "secret"));
        Assert.Equal(8765, RemoteCode.PortOrDefault(null));
        Assert.Equal(8765, RemoteCode.PortOrDefault("0"));
        Assert.Equal(8765, RemoteCode.PortOrDefault("70000"));
        Assert.Equal(80, RemoteCode.PortOrDefault("80"));
        Assert.True(RemoteCode.IsListenAddress("127.0.0.1"));
        Assert.True(RemoteCode.IsListenAddress("10.1.2.3"));
        Assert.True(RemoteCode.IsListenAddress("172.16.0.1"));
        Assert.True(RemoteCode.IsListenAddress("172.31.255.1"));
        Assert.True(RemoteCode.IsListenAddress("192.168.1.1"));
        Assert.False(RemoteCode.IsListenAddress("172.15.0.1"));
        Assert.False(RemoteCode.IsListenAddress("172.32.0.1"));
        Assert.False(RemoteCode.IsListenAddress("8.8.8.8"));
        Assert.False(RemoteCode.IsListenAddress("not-an-address"));
    }

    /// <summary>
    /// A known command keeps its numbers. Volume is clamped. A bad body, an unknown command, and a negative index do nothing.
    /// </summary>
    [Fact]
    public void Reader_accepts_known_commands_and_drops_the_rest()
    {
        Assert.Equal(RemoteCommandKind.Play, RemoteCommandReader.Read("{\"command\":\"play\"}")!.Kind);
        Assert.Equal(RemoteCommandKind.Pause, RemoteCommandReader.Read("{\"command\":\"pause\"}")!.Kind);
        Assert.Equal(RemoteCommandKind.Toggle, RemoteCommandReader.Read("{\"command\":\"toggle\"}")!.Kind);
        Assert.Equal(RemoteCommandKind.Stop, RemoteCommandReader.Read("{\"command\":\"stop\"}")!.Kind);
        Assert.Equal(RemoteCommandKind.Next, RemoteCommandReader.Read("{\"command\":\"next\"}")!.Kind);
        Assert.Equal(RemoteCommandKind.Previous, RemoteCommandReader.Read("{\"command\":\"previous\"}")!.Kind);
        Assert.Equal(12_000, RemoteCommandReader.Read("{\"command\":\"seek\",\"positionMs\":12000}")!.PositionMs);
        Assert.Equal(0, RemoteCommandReader.Read("{\"command\":\"setVolume\",\"volume\":-4}")!.Volume);
        Assert.Equal(100, RemoteCommandReader.Read("{\"command\":\"setVolume\",\"volume\":140}")!.Volume);
        Assert.Equal(40, RemoteCommandReader.Read("{\"command\":\"setVolume\",\"volume\":40}")!.Volume);
        Assert.Equal(0, RemoteCommandReader.Read("{\"command\":\"playIndex\",\"index\":0}")!.Index);
        Assert.True(RemoteCommandReader.Read("{\"command\":\"shuffle\",\"enabled\":true}")!.Enabled);
        Assert.False(RemoteCommandReader.Read("{\"command\":\"shuffle\",\"enabled\":false}")!.Enabled);
        var moved = RemoteCommandReader.Read("{\"command\":\"move\",\"from\":2,\"to\":0}")!;
        Assert.Equal(RemoteCommandKind.Move, moved.Kind);
        Assert.Equal(2, moved.Index);
        Assert.Equal(0, moved.ToIndex);
        var library = RemoteCommandReader.Read("{\"command\":\"playLibrary\",\"tab\":\"hymns\",\"index\":3}")!;
        Assert.Equal(RemoteCommandKind.PlayLibrary, library.Kind);
        Assert.Equal("hymns", library.TabId);
        Assert.Equal(3, library.Index);
        var queued = RemoteCommandReader.Read("{\"command\":\"enqueueLibrary\",\"tab\":\"favorites\",\"index\":1}")!;
        Assert.Equal(RemoteCommandKind.EnqueueLibrary, queued.Kind);
        Assert.Equal("favorites", queued.TabId);
        Assert.Equal(1, queued.Index);
        var removed = RemoteCommandReader.Read("{\"command\":\"remove\",\"index\":2}")!;
        Assert.Equal(RemoteCommandKind.Remove, removed.Kind);
        Assert.Equal(2, removed.Index);
        Assert.Equal(RemoteCommandKind.Clear, RemoteCommandReader.Read("{\"command\":\"clear\"}")!.Kind);
        var opened = RemoteCommandReader.Read("{\"command\":\"playPlaylist\",\"name\":\"Sunday\"}")!;
        Assert.Equal(RemoteCommandKind.PlayPlaylist, opened.Kind);
        Assert.Equal("Sunday", opened.Name);
        var queuedList = RemoteCommandReader.Read("{\"command\":\"enqueuePlaylist\",\"name\":\"Choir\"}")!;
        Assert.Equal(RemoteCommandKind.EnqueuePlaylist, queuedList.Kind);
        Assert.Equal("Choir", queuedList.Name);

        Assert.Null(RemoteCommandReader.Read(null));
        Assert.Null(RemoteCommandReader.Read(""));
        Assert.Null(RemoteCommandReader.Read("[]"));
        Assert.Null(RemoteCommandReader.Read("{"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"fly\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"seek\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"setVolume\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playIndex\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playIndex\",\"index\":-1}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"shuffle\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"move\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"move\",\"from\":0}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"move\",\"from\":-1,\"to\":0}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"move\",\"from\":0,\"to\":-1}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playLibrary\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playLibrary\",\"tab\":\"hymns\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playLibrary\",\"tab\":\"\",\"index\":0}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playLibrary\",\"tab\":\"hymns\",\"index\":-1}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"enqueueLibrary\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"enqueueLibrary\",\"tab\":\"hymns\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"remove\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"remove\",\"index\":-1}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playPlaylist\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"playPlaylist\",\"name\":\"\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"enqueuePlaylist\"}"));
        Assert.Null(RemoteCommandReader.Read("{\"command\":\"enqueuePlaylist\",\"name\":\"\"}"));
    }

    /// <summary>
    /// A track, state, volume, shuffle, or row change is sent at once. A playing position waits one second.
    /// </summary>
    [Fact]
    public void Pace_holds_a_playing_position_inside_the_same_second()
    {
        var pace = new RemotePace();
        var playing = Snapshot(RemotePlaybackState.Playing, "Hymn", 0);

        Assert.True(pace.Accepts(playing, 0));
        Assert.False(pace.Accepts(Snapshot(RemotePlaybackState.Playing, "Hymn", 400), 500));
        Assert.True(pace.Accepts(Snapshot(RemotePlaybackState.Playing, "Hymn", 1_200), 1_000));
        Assert.True(pace.Accepts(Snapshot(RemotePlaybackState.Paused, "Hymn", 1_200), 1_000));
        Assert.True(pace.Accepts(Snapshot(RemotePlaybackState.Paused, "Hymn", 1_200, volume: 20), 1_050));
        Assert.True(pace.Accepts(Snapshot(RemotePlaybackState.Paused, "Hymn", 1_200, volume: 20, shuffle: true), 1_050));
        Assert.True(pace.Accepts(Snapshot(RemotePlaybackState.Paused, "Other", 1_200, volume: 20, shuffle: true), 1_050));
        var withRow = Snapshot(RemotePlaybackState.Paused, "Other", 1_200, volume: 20, shuffle: true, rows: [new RemoteRow(0, "Other", "1:00", true)]);
        Assert.True(pace.Accepts(withRow, 1_050));
        Assert.False(pace.Accepts(withRow, 1_200));
        Assert.True(pace.Accepts(RemoteSnapshot.Playhead(RemotePlaybackState.Paused, "Other", 1_400, 90_000, 20, true), 1_200));
    }

    /// <summary>
    /// The JSON snapshot has the phone fields and no artist or album.
    /// </summary>
    [Fact]
    public void Snapshot_json_has_rows_and_no_artist_or_album()
    {
        var json = Snapshot(
            RemotePlaybackState.Playing,
            "Hymn",
            1_500,
            rows: [new RemoteRow(0, "Hymn", "3:00", true)]).ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("playing", root.GetProperty("state").GetString());
        Assert.Equal("Hymn", root.GetProperty("title").GetString());
        Assert.Equal(1_500, root.GetProperty("positionMs").GetInt64());
        Assert.Equal(90_000, root.GetProperty("durationMs").GetInt64());
        Assert.Equal(80, root.GetProperty("volume").GetInt32());
        Assert.False(root.GetProperty("shuffle").GetBoolean());
        var row = Assert.Single(root.GetProperty("rows").EnumerateArray());
        Assert.Equal(0, row.GetProperty("index").GetInt32());
        Assert.Equal("Hymn", row.GetProperty("title").GetString());
        Assert.Equal("3:00", row.GetProperty("durationText").GetString());
        Assert.True(row.GetProperty("current").GetBoolean());
        Assert.True(root.TryGetProperty("tabs", out var tabs));
        Assert.Equal(JsonValueKind.Array, tabs.ValueKind);
        Assert.True(root.TryGetProperty("playlists", out var playlists));
        Assert.Equal(JsonValueKind.Array, playlists.ValueKind);
        var playhead = RemoteSnapshot.Playhead(RemotePlaybackState.Playing, "Hymn", 2_000, 90_000, 80, false).ToJson();
        using var playheadDocument = JsonDocument.Parse(playhead);
        Assert.Equal(2_000, playheadDocument.RootElement.GetProperty("positionMs").GetInt64());
        Assert.False(playheadDocument.RootElement.TryGetProperty("tabs", out _));
        Assert.False(playheadDocument.RootElement.TryGetProperty("rows", out _));
        Assert.False(playheadDocument.RootElement.TryGetProperty("playlists", out _));
        Assert.False(root.TryGetProperty("artist", out _));
        Assert.False(root.TryGetProperty("album", out _));
        Assert.DoesNotContain("artist", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("album", json, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The page opens without a token. Commands still need one. A public address is not bound.
    /// </summary>
    [Fact]
    public async Task Host_refuses_a_bad_token_and_serves_the_phone_page_on_loopback()
    {
        var host = new RemoteControlHost();
        var port = FreePort();
        try
        {
            var mixed = host.Start(port, ["8.8.8.8", "127.0.0.1"], "abcd2345");
            Assert.True(mixed.Listening);

            using var client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + port + "/") };
            var open = await client.GetAsync("/");
            Assert.Equal(HttpStatusCode.OK, open.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/generate_204")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/events")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"k\":\"wrongkey\"}", Encoding.UTF8, "application/json"))).StatusCode);

            var paired = await client.GetAsync("/?k=abcd2345");
            Assert.Equal(HttpStatusCode.OK, paired.StatusCode);
            Assert.True(paired.Headers.TryGetValues("Set-Cookie", out var cookies));
            Assert.Contains(cookies, value => value.StartsWith("adoracion_k=", StringComparison.Ordinal));

            var page = await paired.Content.ReadAsStringAsync();
            Assert.Contains("id=\"up-next\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"track-count\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"now-title\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"seek\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"elapsed\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"duration\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"search\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"volume\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"shuffle\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"previous\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"play\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"next\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"repeat\" disabled", page, StringComparison.Ordinal);
            Assert.Contains("id=\"offline\"", page, StringComparison.Ordinal);
            Assert.Contains("armOffline(false)", page, StringComparison.Ordinal);
            Assert.Contains("body: JSON.stringify({ k: token })", page, StringComparison.Ordinal);
            Assert.Contains("location.replace(location.pathname + \"?v=\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"pair\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"token\"", page, StringComparison.Ordinal);
            Assert.Contains("class=\"pin-digit\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"pair-row\"", page, StringComparison.Ordinal);
            Assert.Contains("className = \"grip\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"move\"", page, StringComparison.Ordinal);
            Assert.Contains("className = \"swipe-row\"", page, StringComparison.Ordinal);
            Assert.Contains("className = \"swipe-delete\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"remove\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"clear-playlist\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"open-playlist\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"remote-language\"", page, StringComparison.Ordinal);
            Assert.Contains("remoteI18n", page, StringComparison.Ordinal);
            Assert.Contains("id=\"menu\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"clear\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"playPlaylist\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"enqueuePlaylist\"", page, StringComparison.Ordinal);
            Assert.Contains("id=\"library-tabs\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"playLibrary\"", page, StringComparison.Ordinal);
            Assert.Contains("command: \"enqueueLibrary\"", page, StringComparison.Ordinal);
            Assert.Contains("libraryTabId = \"hymns\"", page, StringComparison.Ordinal);
            Assert.Contains("snapshot.tabs = previous.tabs", page, StringComparison.Ordinal);
            Assert.Contains("serviceWorker", page, StringComparison.Ordinal);
            Assert.Contains("href=\"/favicon.ico\"", page, StringComparison.Ordinal);
            Assert.DoesNotContain("artist", page, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("album", page, StringComparison.OrdinalIgnoreCase);
            var favicon = await client.GetAsync("/favicon.ico");
            Assert.Equal(HttpStatusCode.OK, favicon.StatusCode);
            Assert.Equal("image/x-icon", favicon.Content.Headers.ContentType?.MediaType);
            var iconBytes = await favicon.Content.ReadAsByteArrayAsync();
            Assert.True(iconBytes.Length > 16);
            Assert.Equal(0, iconBytes[0]);
            Assert.Equal(0, iconBytes[1]);
            Assert.Equal(1, iconBytes[2]);
            Assert.Equal(0, iconBytes[3]);
            var worker = await client.GetAsync("/sw.js");
            Assert.Equal(HttpStatusCode.OK, worker.StatusCode);

            using var jar = new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() };
            using var authed = new HttpClient(jar) { BaseAddress = new Uri("http://127.0.0.1:" + port + "/") };
            Assert.Equal(HttpStatusCode.NoContent, (await authed.PostAsync(
                "/session",
                new StringContent("{\"k\":\"abcd2345\"}", Encoding.UTF8, "application/json"))).StatusCode);

            RemoteCommand? received = null;
            host.CommandReceived += (_, command) => received = command;
            var posted = await authed.PostAsync(
                "/command",
                new StringContent("{\"command\":\"seek\",\"positionMs\":12000}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.NoContent, posted.StatusCode);
            // The host answers 204 before it raises CommandReceived.
            await WaitUntil(() => received is not null);
            Assert.Equal(RemoteCommandKind.Seek, received!.Kind);
            Assert.Equal(12_000, received.PositionMs);
            var ignored = await authed.PostAsync(
                "/command",
                new StringContent("{\"command\":\"fly\"}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.NoContent, ignored.StatusCode);
            Assert.Equal(RemoteCommandKind.Seek, received.Kind);

            var blocked = new RemoteControlHost();
            var failure = blocked.Start(port, ["127.0.0.1"], "zzzzzzzz");
            Assert.False(failure.Listening);
            Assert.False(string.IsNullOrEmpty(failure.Error));
            Assert.DoesNotContain("zzzzzzzz", failure.Error, StringComparison.Ordinal);
            var nowhere = host.Start(port, ["8.8.8.8"], "abcd2345");
            Assert.False(nowhere.Listening);
        }
        finally
        {
            host.Stop();
        }
    }

    /// <summary>
    /// Playing, paused, stopped, and a held image publish the session, including the rows.
    /// A playing position inside the same second is not published again.
    /// </summary>
    [Fact]
    public async Task Sync_publishes_states_rows_and_holds_the_playhead()
    {
        var recorded = new RecordingHost();
        using var pair = Pair();
        long now = 5_000;
        pair.Playback.Duration = 90_000;
        pair.Playlist.Add(Audio("Hymn"));
        pair.Playlist.Add(Audio("Next"));
        var sync = new RemoteControlSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler(), () => now);

        var idle = recorded.Updates[^1];
        Assert.Equal(RemotePlaybackState.Stopped, idle.State);
        Assert.Equal(string.Empty, idle.Title);
        Assert.Equal(2, idle.Rows.Count);
        Assert.DoesNotContain(idle.Rows, row => row.Current);

        pair.Player.TogglePlayPauseCommand.Execute(null);
        var playing = recorded.Updates[^1];
        Assert.Equal(RemotePlaybackState.Playing, playing.State);
        Assert.Equal("Hymn", playing.Title);
        Assert.Equal(0, playing.Rows[0].Index);
        Assert.True(playing.Rows[0].Current);
        Assert.False(playing.Rows[1].Current);

        var count = recorded.Updates.Count;
        pair.Player.CurrentTimeMs = 1_500;
        Assert.Equal(count, recorded.Updates.Count);
        now = 6_000;
        pair.Player.CurrentTimeMs = 2_500;
        Assert.Equal(count + 1, recorded.Updates.Count);
        Assert.Equal(2_500, recorded.Updates[^1].PositionMs);
        Assert.False(recorded.Updates[^1].IncludeRows);
        Assert.False(recorded.Updates[^1].IncludeLibrary);

        pair.Player.TogglePlayPauseCommand.Execute(null);
        Assert.Equal(RemotePlaybackState.Paused, recorded.Updates[^1].State);
        Assert.Equal("Hymn", recorded.Updates[^1].Title);

        pair.Player.StopCommand.Execute(null);
        var stopped = recorded.Updates[^1];
        Assert.Equal(RemotePlaybackState.Stopped, stopped.State);
        Assert.Equal(string.Empty, stopped.Title);

        await pair.Playlist.PlayFromLibraryAsync(Image("slide.png"));
        var held = recorded.Updates[^1];
        Assert.Equal(RemotePlaybackState.Stopped, held.State);
        Assert.Equal("Slide", held.Title);
        Assert.Contains(held.Rows, row => row.Title == "Slide" && row.Current);
        sync.Close();
    }

    /// <summary>
    /// Each phone command runs the matching transport command once. Seek, volume, and a row carry their numbers.
    /// </summary>
    [Fact]
    public void Commands_follow_the_transport_guards()
    {
        var recorded = new RecordingHost();
        using var pair = Pair();
        pair.Playback.Duration = 90_000;
        pair.Playlist.Add(Audio("One"));
        pair.Playlist.Add(Audio("Two"));
        var sync = new RemoteControlSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());
        pair.Playlist.SelectedItem = pair.Playlist.Items[0];

        recorded.Raise(new RemoteCommand(RemoteCommandKind.Play));
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Play));
        Assert.Equal("One", pair.Playlist.Items.Single(item => item.IsCurrent).Title);
        Assert.Single(pair.Playback.Calls, call => call == "play:one.mp3");
        recorded.Raise(new RemoteCommand(RemoteCommandKind.PlayIndex, index: 9));
        Assert.Equal("One", pair.Playlist.Items.Single(item => item.IsCurrent).Title);

        recorded.Raise(new RemoteCommand(RemoteCommandKind.Pause));
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Pause));
        Assert.Equal(1, pair.Playback.Calls.Count(call => call == "pause"));

        recorded.Raise(new RemoteCommand(RemoteCommandKind.Toggle));
        Assert.True(pair.Player.IsPlaying);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Seek, positionMs: 12_000));
        Assert.Equal(12_000, pair.Player.CurrentTimeMs);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.SetVolume, volume: 40));
        Assert.Equal(40, pair.Player.Volume);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Shuffle, enabled: true));
        Assert.True(pair.Playlist.IsShuffleOn);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Move, index: 1, toIndex: 0));
        Assert.Equal("Two", pair.Playlist.Items[0].Title);
        Assert.Equal("One", pair.Playlist.Items[1].Title);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Move, index: 9, toIndex: 0));
        Assert.Equal("Two", pair.Playlist.Items[0].Title);
        pair.Playlist.Add(Audio("Three"));
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Remove, index: 2));
        Assert.Equal(2, pair.Playlist.Items.Count);
        Assert.Equal("Two", pair.Playlist.Items[0].Title);
        Assert.Equal("One", pair.Playlist.Items[1].Title);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Remove, index: 9));
        Assert.Equal(2, pair.Playlist.Items.Count);
        pair.Playlist.Add(Audio("Extra"));
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Clear));
        Assert.Equal("One", Assert.Single(pair.Playlist.Items).Title);
        pair.Playlist.Add(Audio("Two"));

        var beforeNext = pair.Playback.Calls.Count;
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Next));
        Assert.True(pair.Playback.Calls.Count > beforeNext);
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Previous));
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Stop));
        Assert.False(pair.Player.IsPlaying);

        pair.Playback.Duration = 0;
        pair.Player.TogglePlayPauseCommand.Execute(null);
        var time = pair.Player.CurrentTimeMs;
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Seek, positionMs: 4_000));
        Assert.Equal(time, pair.Player.CurrentTimeMs);

        pair.Player.StopCommand.Execute(null);
        var stoppedAt = pair.Player.CurrentTimeMs;
        recorded.Raise(new RemoteCommand(RemoteCommandKind.Seek, positionMs: 9_000));
        Assert.Equal(stoppedAt, pair.Player.CurrentTimeMs);
        sync.Close();
    }

    /// <summary>
    /// Phone search publishes library tabs. playLibrary starts that library file through the playlist.
    /// </summary>
    [Fact]
    public async Task Sync_publishes_library_tabs_and_playLibrary_starts_a_file()
    {
        var recorded = new RecordingHost();
        using var pair = Pair();
        var root = Path.Combine(Path.GetTempPath(), "adoracion-remote-lib-" + Guid.NewGuid().ToString("N"));
        var hymnsFolder = Path.Combine(root, HymnLibraryLocation.MusicFolderName);
        Directory.CreateDirectory(hymnsFolder);
        await File.WriteAllBytesAsync(Path.Combine(hymnsFolder, "hymn.mp3"), [1]);
        try
        {
            var library = new LibraryViewModel(
                pair.Playback,
                new FakeFavoriteStore(new MediaPathComparer(ignoreCase: true)),
                new IdleReveal(),
                pair.Dialogs,
                new HymnLibraryScanner(new MediaPathComparer(ignoreCase: true)),
                root,
                legacyFolder: null,
                configuredFolders: Array.Empty<string>());
            library.WaitForSelectedTab();
            library.PlayInPlaylist = pair.Playlist.PlayFromLibraryAsync;
            library.Enqueue = pair.Playlist.Add;
            var sync = new RemoteControlSync(
                pair.Player,
                pair.Playlist,
                recorded,
                new ImmediateScheduler(),
                library: library);

            var published = Assert.Single(recorded.Updates);
            var hymns = Assert.Single(published.Tabs, tab => tab.Id == "hymns");
            Assert.Contains(published.Tabs, tab => tab.Id == "favorites");
            Assert.Contains(hymns.Files, file => file.Title == "hymn.mp3");

            recorded.Raise(new RemoteCommand(RemoteCommandKind.EnqueueLibrary, index: 0, tabId: "hymns"));
            await WaitUntil(() => pair.Playlist.Items.Count == 1);
            Assert.Equal("hymn.mp3", pair.Playlist.Items[0].Title);
            Assert.False(pair.Playlist.Items[0].IsCurrent);

            recorded.Raise(new RemoteCommand(RemoteCommandKind.PlayLibrary, index: 0, tabId: "hymns"));
            await WaitUntil(() => pair.Playlist.Items.Any(item => item.IsCurrent));
            Assert.Contains(pair.Playlist.Items, item => item.Title == "hymn.mp3" && item.IsCurrent);
            sync.Close();
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    /// <summary>
    /// Saved playlist names are published. playPlaylist replaces and starts. enqueuePlaylist appends.
    /// </summary>
    [Fact]
    public async Task Sync_publishes_saved_playlists_and_open_commands_load_them()
    {
        var store = new FakePlaylistStore();
        store.Save("Sunday", [Audio("Alpha"), Audio("Beta")]);
        store.Save("Choir", [Audio("Gamma")]);
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var dialogs = new CountingDialogs();
        var playlist = new PlaylistViewModel(session, playback, dialogs, store: store, fileExists: _ => true);
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new TickOnceClock(), session);
        var recorded = new RecordingHost();
        var sync = new RemoteControlSync(player, playlist, recorded, new ImmediateScheduler());

        var published = Assert.Single(recorded.Updates);
        Assert.Equal(new[] { "Choir", "Sunday" }, published.Playlists);

        recorded.Raise(new RemoteCommand(RemoteCommandKind.EnqueuePlaylist, name: "Choir"));
        await WaitUntil(() => playlist.Items.Count == 1);
        Assert.Equal("Gamma", playlist.Items[0].Title);
        Assert.False(playlist.Items[0].IsCurrent);

        recorded.Raise(new RemoteCommand(RemoteCommandKind.PlayPlaylist, name: "Sunday"));
        await WaitUntil(() => playlist.Items.Count == 2 && playlist.Items.Any(item => item.IsCurrent));
        Assert.Equal("Alpha", playlist.Items[0].Title);
        Assert.Equal("Beta", playlist.Items[1].Title);
        Assert.True(playlist.Items[0].IsCurrent);
        sync.Close();
        player.Dispose();
    }

    /// <summary>
    /// playIndex starts that row. A missing file keeps the playing row and shows the dialog.
    /// </summary>
    [Fact]
    public async Task PlayIndex_starts_the_row_and_a_missing_file_stays_put()
    {
        var recorded = new RecordingHost();
        using var pair = Pair(path => path != "gone.mp3");
        pair.Playlist.Add(Audio("One"));
        pair.Playlist.Add(Audio("Gone", "gone.mp3"));
        pair.Playlist.Add(Audio("Three"));
        var sync = new RemoteControlSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());

        recorded.Raise(new RemoteCommand(RemoteCommandKind.PlayIndex, index: 2));
        await WaitUntil(() => pair.Playlist.Items[2].IsCurrent);
        Assert.True(pair.Playlist.Items[2].IsCurrent);
        Assert.Contains(pair.Playback.Calls, call => call.Contains("three.mp3", StringComparison.Ordinal));

        recorded.Raise(new RemoteCommand(RemoteCommandKind.PlayIndex, index: 1));
        await WaitUntil(() => pair.Playlist.Items[1].IsMissing);
        Assert.True(pair.Playlist.Items[2].IsCurrent);
        Assert.True(pair.Playlist.Items[1].IsMissing);
        Assert.Equal(1, pair.Dialogs.Errors);
        sync.Close();
    }

    /// <summary>
    /// A held image ignores seek.
    /// </summary>
    [Fact]
    public async Task Seek_is_ignored_for_a_held_image()
    {
        var recorded = new RecordingHost();
        using var pair = Pair();
        pair.Playback.Duration = 90_000;
        var sync = new RemoteControlSync(pair.Player, pair.Playlist, recorded, new ImmediateScheduler());
        await pair.Playlist.PlayFromLibraryAsync(Image("slide.png"));

        recorded.Raise(new RemoteCommand(RemoteCommandKind.Seek, positionMs: 4_000));

        Assert.Equal(0, pair.Player.CurrentTimeMs);
        sync.Close();
    }

    /// <summary>
    /// The switch defaults to off. On reveals the QR. Off stops the host and the access point and hides it.
    /// </summary>
    [Fact]
    public void Switch_starts_and_stops_the_host()
    {
        var store = new FakeSettingsStore();
        var host = new FakeHost();
        var link = new FakeLink { Associated = true, Addresses = ["192.168.1.42"] };
        var point = new FakePoint();
        var page = new RemoteSettingsViewModel(store, host, link, point);

        Assert.False(page.IsEnabled);
        Assert.Equal("8765", page.Port);
        Assert.Null(page.QrPng);
        Assert.Null(page.WifiQrPng);
        Assert.Equal(string.Empty, page.AddressText);
        Assert.Equal(string.Empty, page.PassphraseText);
        Assert.Equal(0, host.Starts);

        page.IsEnabled = true;

        Assert.True(page.IsEnabled);
        Assert.True(page.IsMdnsEnabled);
        Assert.True(host.Listening);
        Assert.NotNull(page.QrPng);
        Assert.Contains("adoracion-remote.local:8765", page.AddressText, StringComparison.Ordinal);
        Assert.Contains("192.168.1.42:8765", page.AddressText, StringComparison.Ordinal);
        Assert.Contains("adoracion-remote.local:8765", page.UrlText, StringComparison.Ordinal);
        Assert.Contains("?k=", page.UrlText, StringComparison.Ordinal);
        Assert.Null(page.WifiQrPng);
        Assert.Null(page.WifiPayload);
        Assert.Equal(0, point.Starts);
        Assert.Equal("true", store.GetSetting(SettingKeys.RemoteEnabled, "false"));
        Assert.Equal("true", store.GetSetting(SettingKeys.RemoteMdns, "false"));
        var token = TokenOf(page.UrlText);
        Assert.DoesNotContain(token, store.GetSetting(SettingKeys.RemoteEnabled, ""), StringComparison.Ordinal);
        Assert.DoesNotContain(token, store.GetSetting(SettingKeys.RemotePort, ""), StringComparison.Ordinal);

        page.IsMdnsEnabled = false;
        Assert.Equal("false", store.GetSetting(SettingKeys.RemoteMdns, "true"));
        Assert.Contains("192.168.1.42:8765", page.UrlText, StringComparison.Ordinal);
        Assert.DoesNotContain("adoracion-remote.local", page.UrlText, StringComparison.Ordinal);
        Assert.Equal(token, TokenOf(page.UrlText));

        page.IsEnabled = false;

        Assert.False(host.Listening);
        Assert.Null(page.QrPng);
        Assert.Equal(string.Empty, page.AddressText);
        Assert.Equal(string.Empty, page.PassphraseText);
        Assert.False(point.Up);
        Assert.Equal("false", store.GetSetting(SettingKeys.RemoteEnabled, "true"));
    }

    /// <summary>
    /// A saved "on" waits for the operator window. A saved port outside the range is 8765. Changing the port replaces the token.
    /// </summary>
    [Fact]
    public void Saved_switch_starts_later_and_a_new_port_replaces_the_token()
    {
        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.RemoteEnabled, "true");
        store.SetSetting(SettingKeys.RemotePort, "99999");
        var host = new FakeHost();
        var page = new RemoteSettingsViewModel(store, host, new FakeLink { Associated = true, Addresses = ["10.0.0.8"] }, new FakePoint());

        Assert.True(page.IsEnabled);
        Assert.Equal("8765", page.Port);
        Assert.Equal(0, host.Starts);
        Assert.Null(page.QrPng);

        page.StartSaved();

        Assert.True(host.Listening);
        Assert.NotNull(page.QrPng);
        var first = TokenOf(page.UrlText);
        page.Port = "9000";
        Assert.NotEqual(first, TokenOf(page.UrlText));
        Assert.Contains(":9000/", page.UrlText, StringComparison.Ordinal);
        Assert.Equal("9000", store.GetSetting(SettingKeys.RemotePort, ""));
        Assert.DoesNotContain(first, store.GetSetting(SettingKeys.RemotePort, ""), StringComparison.Ordinal);
        Assert.DoesNotContain(TokenOf(page.UrlText), store.GetSetting(SettingKeys.RemoteEnabled, ""), StringComparison.Ordinal);

        page.Port = "nope";
        Assert.Equal("9000", page.Port);
    }

    /// <summary>
    /// The access-point option is only offered when neither Wi-Fi nor Ethernet is connected, and starts only when enabled.
    /// </summary>
    [Fact]
    public async Task Access_point_is_offered_only_without_network_and_starts_when_enabled()
    {
        var joinedPoint = new FakePoint();
        var joined = new RemoteSettingsViewModel(
            new FakeSettingsStore(),
            new FakeHost(),
            new FakeLink { Associated = true, Addresses = ["192.168.1.42"] },
            joinedPoint);
        Assert.False(joined.ShowAccessPointOption);
        joined.IsAccessPointEnabled = true;
        joined.IsEnabled = true;
        Assert.Equal(0, joinedPoint.Starts);
        Assert.Contains("192.168.1.42", joined.AddressText, StringComparison.Ordinal);
        Assert.Null(joined.WifiPayload);

        var ethernetPoint = new FakePoint();
        var ethernet = new RemoteSettingsViewModel(
            new FakeSettingsStore(),
            new FakeHost(),
            new FakeLink { Associated = false, Ethernet = true, Addresses = ["192.168.0.20"] },
            ethernetPoint);
        Assert.False(ethernet.ShowAccessPointOption);
        ethernet.IsAccessPointEnabled = true;
        ethernet.IsEnabled = true;
        Assert.Equal(0, ethernetPoint.Starts);
        Assert.Contains("192.168.0.20:8765", ethernet.AddressText, StringComparison.Ordinal);
        Assert.Null(ethernet.WifiPayload);

        var point = new FakePoint
        {
            Result = WirelessStart.Ready("DIRECT-Adoracion-0042", "abcdefghij", "10.42.0.1")
        };
        var offlineStore = new FakeSettingsStore();
        var open = new RemoteSettingsViewModel(
            offlineStore,
            new FakeHost { Captive = false },
            new FakeLink { Associated = false, Ethernet = false },
            point);
        Assert.True(open.ShowAccessPointOption);
        Assert.False(open.IsAccessPointEnabled);
        Assert.False(open.CanUseRemoteControl);
        Assert.True(open.ShowNoNetworkNotice);

        open.IsEnabled = true;
        Assert.Equal(0, point.Starts);
        Assert.Null(open.WifiPayload);
        Assert.False(open.ShowAddress);
        Assert.False(open.ShowQr);

        open.IsAccessPointEnabled = true;
        Assert.Equal("true", offlineStore.GetSetting(SettingKeys.RemoteAccessPoint, "false"));
        Assert.True(open.CanUseRemoteControl);
        Assert.False(open.ShowNoNetworkNotice);
        await WaitUntil(() => open.ShowQr);
        Assert.True(open.ShowAddress);
        Assert.True(open.ShowQr);
        Assert.Equal(1, point.Starts);
        Assert.True(point.Up);
        Assert.Equal("WIFI:T:WPA;S:DIRECT-Adoracion-0042;P:abcdefghij;;", open.WifiPayload);
        Assert.NotNull(open.WifiQrPng);
        Assert.NotNull(open.QrPng);
        Assert.Contains("adoracion-remote.local:8765", open.UrlText, StringComparison.Ordinal);
        Assert.Contains("10.42.0.1:8765", open.AddressText, StringComparison.Ordinal);
        Assert.Equal("The browser will not open by itself. Scan the page code.", open.CaptiveText);
        Assert.Equal("abcdefghij", open.PassphraseText);

        open.IsAccessPointEnabled = false;
        Assert.Equal("false", offlineStore.GetSetting(SettingKeys.RemoteAccessPoint, "true"));
        await WaitUntil(() => open.WifiQrPng is null && open.QrPng is not null);
        Assert.False(point.Up);
        Assert.Null(open.WifiQrPng);
        Assert.NotNull(open.QrPng);
        Assert.Equal(string.Empty, open.PassphraseText);

        open.IsEnabled = false;
        Assert.Null(open.QrPng);

        var failed = new FakePoint { Result = WirelessStart.Failed("No radio") };
        var failedPage = new RemoteSettingsViewModel(
            new FakeSettingsStore(),
            new FakeHost(),
            new FakeLink { Associated = false, Ethernet = false },
            failed);
        failedPage.IsAccessPointEnabled = true;
        failedPage.IsEnabled = true;
        // The error is written before the host starts and before the page QR is drawn.
        await WaitUntil(() => failedPage.AccessPointError == "No radio" && failedPage.QrPng is not null);

        Assert.Equal("No radio", failedPage.AccessPointError);
        Assert.NotNull(failedPage.QrPng);
        Assert.Null(failedPage.WifiPayload);
        Assert.False(failed.Up);
    }

    /// <summary>
    /// Turning the access point on returns before the radio finishes, so the operator thread can keep painting.
    /// </summary>
    [Fact]
    public async Task Access_point_start_does_not_wait_on_the_caller()
    {
        var point = new FakePoint
        {
            Result = WirelessStart.Ready("DIRECT-Adoracion-0042", "abcdefghij", "10.42.0.1"),
            Hold = new ManualResetEventSlim(false)
        };
        var page = new RemoteSettingsViewModel(
            new FakeSettingsStore(),
            new FakeHost(),
            new FakeLink { Associated = false, Ethernet = false },
            point);
        page.IsAccessPointEnabled = true;
        page.IsEnabled = true;

        Assert.True(page.IsEnabled);
        Assert.False(point.Up);
        Assert.Null(page.QrPng);

        point.Hold.Set();
        await WaitUntil(() => page.QrPng is not null);
        Assert.True(point.Up);
        Assert.Equal(1, point.Starts);
    }

    /// <summary>
    /// A failed bind turns the switch off, stores that, and does not throw.
    /// </summary>
    [Fact]
    public void Failed_bind_turns_the_switch_off()
    {
        var store = new FakeSettingsStore();
        var host = new FakeHost { Result = RemoteListenResult.Failed("The port is taken.") };
        var page = new RemoteSettingsViewModel(store, host, new FakeLink { Associated = true }, new FakePoint());

        page.IsEnabled = true;

        Assert.False(page.IsEnabled);
        Assert.Equal("The port is taken.", page.HostError);
        Assert.Null(page.QrPng);
        Assert.Equal("false", store.GetSetting(SettingKeys.RemoteEnabled, "true"));
    }

    /// <summary>
    /// A pairing PIN grants the session cookie once. A wrong PIN, an expired PIN, and a fifth miss refuse.
    /// </summary>
    [Fact]
    public async Task Host_redeems_a_pairing_pin_once()
    {
        var now = new DateTime(2026, 4, 1, 12, 0, 0, DateTimeKind.Utc);
        var host = new RemoteControlHost(() => now);
        var port = FreePort();
        try
        {
            Assert.Equal(string.Empty, host.BeginPairPin());
            Assert.True(host.Start(port, ["127.0.0.1"], "abcd2345").Listening);
            var pin = host.BeginPairPin();
            Assert.Matches(@"^\d{6}$", pin);
            var wrong = pin == "000000" ? "999999" : "000000";

            using var client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + port + "/") };
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + wrong + "\"}", Encoding.UTF8, "application/json"))).StatusCode);

            using var jar = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
            using var authed = new HttpClient(jar) { BaseAddress = new Uri("http://127.0.0.1:" + port + "/") };
            var granted = await authed.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + pin + "\"}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.NoContent, granted.StatusCode);
            Assert.True(granted.Headers.TryGetValues("Set-Cookie", out var cookies));
            Assert.Contains(cookies, value => value.StartsWith("adoracion_k=abcd2345", StringComparison.Ordinal));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + pin + "\"}", Encoding.UTF8, "application/json"))).StatusCode);

            var second = host.BeginPairPin();
            now = now.AddSeconds(31);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + second + "\"}", Encoding.UTF8, "application/json"))).StatusCode);

            var third = host.BeginPairPin();
            now = now.AddSeconds(-31);
            var miss = third == "111111" ? "222222" : "111111";
            for (var i = 0; i < RemoteCode.PairPinMaxAttempts; i++)
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                    "/session",
                    new StringContent("{\"pin\":\"" + miss + "\"}", Encoding.UTF8, "application/json"))).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + third + "\"}", Encoding.UTF8, "application/json"))).StatusCode);
        }
        finally
        {
            host.Stop();
        }
    }

    /// <summary>
    /// After a PIN pair, the cookie keeps the session. A refresh can open events and re-check the token without a new PIN.
    /// </summary>
    [Fact]
    public async Task Host_keeps_the_session_cookie_after_a_pairing_pin()
    {
        var host = new RemoteControlHost();
        var port = FreePort();
        try
        {
            Assert.True(host.Start(port, ["127.0.0.1"], "abcd2345").Listening);
            var pin = host.BeginPairPin();

            using var jar = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
            using var client = new HttpClient(jar) { BaseAddress = new Uri("http://127.0.0.1:" + port + "/") };
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + pin + "\"}", Encoding.UTF8, "application/json"))).StatusCode);

            // The one-shot PIN is spent. The cookie still authorizes the phone.
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
                "/session",
                new StringContent("{\"pin\":\"" + pin + "\"}", Encoding.UTF8, "application/json"))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(
                "/session",
                new StringContent("{\"k\":\"abcd2345\"}", Encoding.UTF8, "application/json"))).StatusCode);

            using var events = await client.GetAsync("/events", HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.OK, events.StatusCode);
            Assert.Equal("text/event-stream", events.Content.Headers.ContentType?.MediaType);

            var page = await (await client.GetAsync("/")).Content.ReadAsStringAsync();
            Assert.Contains("readCookie", page, StringComparison.Ordinal);
            Assert.Contains("isPairPin", page, StringComparison.Ordinal);
            Assert.Contains("adoracion_k", page, StringComparison.Ordinal);
            Assert.Contains("popstate", page, StringComparison.Ordinal);
        }
        finally
        {
            host.Stop();
        }
    }

    /// <summary>
    /// mDNS is on by default. The QR uses adoracion-remote.local. Turning the toggle off keeps the token and uses an IP.
    /// </summary>
    [Fact]
    public void Mdns_defaults_on_and_the_toggle_keeps_the_token()
    {
        var store = new FakeSettingsStore();
        var host = new FakeHost();
        var mdns = new FakeMdns();
        var page = new RemoteSettingsViewModel(
            store,
            host,
            new FakeLink { Associated = true, Addresses = ["192.168.1.42"] },
            new FakePoint(),
            mdns: mdns);

        Assert.True(page.IsMdnsEnabled);
        Assert.Equal("true", store.GetSetting(SettingKeys.RemoteMdns, "false"));
        page.IsEnabled = true;

        Assert.Equal(1, mdns.Starts);
        Assert.True(mdns.Up);
        Assert.Contains("adoracion-remote.local:8765", page.UrlText, StringComparison.Ordinal);
        var token = TokenOf(page.UrlText);

        page.IsMdnsEnabled = false;
        Assert.False(mdns.Up);
        Assert.Equal("false", store.GetSetting(SettingKeys.RemoteMdns, "true"));
        Assert.Contains("192.168.1.42:8765", page.UrlText, StringComparison.Ordinal);
        Assert.Equal(token, TokenOf(page.UrlText));

        page.IsMdnsEnabled = true;
        Assert.Equal(2, mdns.Starts);
        Assert.True(mdns.Up);
        Assert.Contains("adoracion-remote.local:8765", page.UrlText, StringComparison.Ordinal);
        Assert.Equal(token, TokenOf(page.UrlText));

        page.IsEnabled = false;
        Assert.False(mdns.Up);
    }

    /// <summary>
    /// The pairing button shows a short PIN while listening. Turning the switch off clears it. The PIN is not stored.
    /// </summary>
    [Fact]
    public void Pairing_pin_shows_while_listening_and_clears_when_off()
    {
        var store = new FakeSettingsStore();
        var host = new FakeHost();
        var page = new RemoteSettingsViewModel(
            store,
            host,
            new FakeLink { Associated = true, Addresses = ["192.168.1.42"] },
            new FakePoint());

        Assert.False(page.CreatePairPinCommand.CanExecute(null));
        page.IsEnabled = true;
        Assert.True(page.CreatePairPinCommand.CanExecute(null));
        Assert.False(page.ShowPairPin);

        page.CreatePairPinCommand.Execute(null);

        Assert.Equal("123 456", page.PairPinText);
        Assert.Equal("123456", host.PairPin);
        Assert.True(page.ShowPairPin);
        Assert.Equal(30, page.PairPinSecondsLeft);
        Assert.DoesNotContain("123456", store.GetSetting(SettingKeys.RemoteEnabled, ""), StringComparison.Ordinal);
        Assert.DoesNotContain("123456", store.GetSetting(SettingKeys.RemotePort, ""), StringComparison.Ordinal);

        page.IsEnabled = false;
        Assert.Equal(string.Empty, page.PairPinText);
        Assert.Equal(string.Empty, host.PairPin);
        Assert.False(page.ShowPairPin);
        Assert.False(page.CreatePairPinCommand.CanExecute(null));
    }

    private static async Task WaitUntil(Func<bool> ready)
    {
        var until = DateTime.UtcNow.AddSeconds(2);
        while (!ready() && DateTime.UtcNow < until)
            await Task.Delay(10);

        Assert.True(ready());
    }

    private static string TokenOf(string url)
    {
        var query = new Uri(url).Query.TrimStart('?');
        return query.Split('&').Select(part => part.Split('=', 2)).Single(part => part[0] == "k")[1];
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static RemoteSnapshot Snapshot(
        RemotePlaybackState state,
        string title,
        long positionMs,
        int volume = 80,
        bool shuffle = false,
        IReadOnlyList<RemoteRow>? rows = null) =>
        new(state, title, positionMs, 90_000, volume, shuffle, rows ?? []);

    private static OperatorPair Pair(Func<string?, bool>? fileExists = null)
    {
        var playback = new FakePlaybackService();
        var session = new PlaylistSession();
        var dialogs = new CountingDialogs();
        var playlist = new PlaylistViewModel(session, playback, dialogs, fileExists: fileExists ?? (_ => true));
        var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new TickOnceClock(), session);
        return new OperatorPair(player, playlist, playback, dialogs);
    }

    private static MediaFile Audio(string name, string? path = null) => new()
    {
        Name = name,
        FilePath = path ?? name.ToLowerInvariant() + ".mp3",
        Type = MediaType.Audio
    };

    private static MediaFile Image(string path) => new()
    {
        Name = "Slide",
        FilePath = path,
        Type = MediaType.Image
    };

    private sealed class OperatorPair : IDisposable
    {
        public OperatorPair(PlayerViewModel player, PlaylistViewModel playlist, FakePlaybackService playback, CountingDialogs dialogs)
        {
            Player = player;
            Playlist = playlist;
            Playback = playback;
            Dialogs = dialogs;
        }

        public PlayerViewModel Player { get; }

        public PlaylistViewModel Playlist { get; }

        public FakePlaybackService Playback { get; }

        public CountingDialogs Dialogs { get; }

        public void Dispose() => Player.Dispose();
    }

    private sealed class RecordingHost : IRemoteControlHost
    {
        public List<RemoteSnapshot> Updates { get; } = new();

        public event EventHandler<RemoteCommand>? CommandReceived;

        public RemoteListenResult Start(int port, IReadOnlyList<string> listenAddresses, string token) => RemoteListenResult.Ok();

        public void Stop()
        {
        }

        public void Publish(RemoteSnapshot snapshot) => Updates.Add(snapshot);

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
        }

        public string BeginPairPin() => string.Empty;

        public void ClearPairPin()
        {
        }

        public bool TryStartCaptive(string phoneUrl) => false;

        public void Raise(RemoteCommand command) => CommandReceived?.Invoke(this, command);
    }

    private sealed class FakeHost : IRemoteControlHost
    {
        public int Starts { get; private set; }

        public bool Listening { get; private set; }

        public string Token { get; private set; } = string.Empty;

        public string PairPin { get; private set; } = string.Empty;

        public bool Captive { get; set; } = true;

        public RemoteListenResult Result { get; set; } = RemoteListenResult.Ok();

        public event EventHandler<RemoteCommand>? CommandReceived
        {
            add { }
            remove { }
        }

        public RemoteListenResult Start(int port, IReadOnlyList<string> listenAddresses, string token)
        {
            Starts++;
            Token = token;
            Listening = Result.Listening;
            return Result;
        }

        public void Stop()
        {
            Listening = false;
            Token = string.Empty;
            PairPin = string.Empty;
        }

        public void Publish(RemoteSnapshot snapshot)
        {
        }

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
        }

        public string BeginPairPin()
        {
            if (Token.Length == 0)
                return string.Empty;

            PairPin = "123456";
            return PairPin;
        }

        public void ClearPairPin() => PairPin = string.Empty;

        public bool TryStartCaptive(string phoneUrl) => Captive;
    }

    private sealed class FakeLink : IWirelessLink
    {
        public bool Associated { get; set; }

        public bool Ethernet { get; set; }

        public IReadOnlyList<string> Addresses { get; set; } = [];

        public bool IsStationAssociated => Associated;

        public bool IsEthernetConnected => Ethernet;

        public IReadOnlyList<string> PrivateAddresses => Addresses;
    }

    private sealed class FakeMdns : IRemoteMdns
    {
        public int Starts { get; private set; }

        public bool Up { get; private set; }

        public string HostName => RemoteMdnsNames.HostName;

        public bool TryStart(int port)
        {
            Starts++;
            Up = true;
            return true;
        }

        public void Stop() => Up = false;
    }

    private sealed class FakePoint : IWirelessAccessPoint
    {
        public int Starts { get; private set; }

        public bool Up { get; private set; }

        public WirelessStart Result { get; set; } = WirelessStart.Failed("down");

        public ManualResetEventSlim? Hold { get; set; }

        public WirelessStart Start()
        {
            Hold?.Wait();
            Starts++;
            Up = Result.Started;
            return Result;
        }

        public void Stop() => Up = false;
    }

    private sealed class CountingDialogs : IDialogService
    {
        public int Errors { get; private set; }

        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title)
        {
            Errors++;
            return Task.FromResult(DialogOutcome.Accept);
        }
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleReveal : IFileReveal
    {
        public void Reveal(string path)
        {
        }
    }

    private sealed class TickOnceClock : IPlaybackClock
    {
        public void Start(Action tick) => tick();

        public void Stop()
        {
        }
    }
}
