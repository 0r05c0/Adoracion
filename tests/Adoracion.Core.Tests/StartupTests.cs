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
using System.Threading.Tasks;
using Adoracion.App;
using Adoracion.Core.Updates;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Playlists;
using Adoracion.Core.Media;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Adoracion.Core.Tests;

/// <summary>
/// Startup picks the engine and the operating-system adapters, then resolves the operator view model.
/// </summary>
public class StartupTests
{
    /// <summary>
    /// Fakes stand in for playback and settings. The operator view model comes from the container.
    /// </summary>
    [Fact]
    public void Operator_view_model_resolves_the_playback_and_settings_ports()
    {
        var playback = new FakePlaybackService();
        var settings = new FakeSettingsStore();
        var services = new ServiceCollection();
        services.AddSingleton<IPlaybackService>(playback);
        services.AddSingleton<ISettingsStore>(settings);
        services.AddSingleton<IFilePickerService, IdlePicker>();
        services.AddSingleton<IUiScheduler, ImmediateScheduler>();
        services.AddSingleton<IPlaybackClock, IdleClock>();
        services.AddSingleton<PlaylistSession>();
        services.AddTransient<PlayerViewModel>();
        using var provider = services.BuildServiceProvider();

        var viewModel = provider.GetRequiredService<PlayerViewModel>();

        Assert.NotNull(viewModel);
        Assert.Same(playback, provider.GetRequiredService<IPlaybackService>());
        Assert.Same(settings, provider.GetRequiredService<ISettingsStore>());
    }

    /// <summary>
    /// Native is the default. LibVLC is used only when it is saved and detection finds it.
    /// </summary>
    [Fact]
    public void Engine_is_native_unless_libvlc_is_saved_and_available()
    {
        var native = new EngineChoice(new FakeSettingsStore(), Available(false));
        Assert.Equal(MediaEngineKind.Native, native.Active);
        Assert.Equal(StartupSelection.MediaFoundation, StartupSelection.Engine(native.Active, windows: true));
        Assert.Equal(StartupSelection.GStreamer, StartupSelection.Engine(native.Active, windows: false));

        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.MediaEngine, EngineChoice.LibVlcSetting);
        var found = new EngineChoice(settings, Available(true));
        Assert.Equal(MediaEngineKind.LibVlc, found.Active);
        Assert.Equal(StartupSelection.LibVlc, StartupSelection.Engine(found.Active, windows: false));

        var missing = new EngineChoice(settings, Available(false));
        Assert.Equal(MediaEngineKind.Native, missing.Active);
        Assert.Equal(StartupSelection.MediaFoundation, StartupSelection.Engine(missing.Active, windows: true));
        Assert.Equal(StartupSelection.GStreamer, StartupSelection.Engine(missing.Active, windows: false));
    }

    /// <summary>
    /// Windows and Linux each keep their own drive list and file reveal.
    /// </summary>
    [Fact]
    public void Windows_and_linux_keep_their_own_drive_and_reveal_adapters()
    {
        Assert.Equal(StartupSelection.Windows, StartupSelection.Drives(windows: true));
        Assert.Equal(StartupSelection.Linux, StartupSelection.Drives(windows: false));
        Assert.Equal(StartupSelection.Windows, StartupSelection.Reveal(windows: true));
        Assert.Equal(StartupSelection.Linux, StartupSelection.Reveal(windows: false));
    }

    /// <summary>
    /// Windows registers the shell thumbnail toolbar. Linux and macOS register the null service.
    /// </summary>
    [Fact]
    public void Thumbnail_toolbar_is_the_shell_on_windows_and_null_elsewhere()
    {
        Assert.Equal(StartupSelection.Windows, StartupSelection.ThumbnailToolbar(windows: true));
        Assert.Equal(StartupSelection.Null, StartupSelection.ThumbnailToolbar(windows: false));
    }

    /// <summary>
    /// Windows registers the media flyout, Linux registers MPRIS, and macOS registers the null service.
    /// </summary>
    [Fact]
    public void System_media_is_the_flyout_on_windows_mpris_on_linux_and_null_on_macos()
    {
        Assert.Equal(StartupSelection.Windows, StartupSelection.SystemMedia(windows: true, linux: false));
        Assert.Equal(StartupSelection.Linux, StartupSelection.SystemMedia(windows: false, linux: true));
        Assert.Equal(StartupSelection.Null, StartupSelection.SystemMedia(windows: false, linux: false));
    }

    /// <summary>
    /// Windows registers the hosted network, Linux registers NetworkManager, and Flatpak and macOS refuse.
    /// </summary>
    [Fact]
    public void Access_point_is_unavailable_inside_flatpak_and_on_macos()
    {
        Assert.Equal(StartupSelection.Windows, StartupSelection.AccessPoint(windows: true, linux: false, flatpak: false));
        Assert.Equal(StartupSelection.Linux, StartupSelection.AccessPoint(windows: false, linux: true, flatpak: false));
        Assert.Equal(StartupSelection.Null, StartupSelection.AccessPoint(windows: false, linux: false, flatpak: false));
        Assert.Equal(StartupSelection.Null, StartupSelection.AccessPoint(windows: true, linux: false, flatpak: true));
        Assert.Equal(StartupSelection.Null, StartupSelection.AccessPoint(windows: false, linux: true, flatpak: true));
    }

    /// <summary>
    /// Flatpak is its own channel. A Windows or Linux id is used only when that variable is empty.
    /// </summary>
    [Fact]
    public void Update_channel_is_flatpak_when_the_id_is_set()
    {
        Assert.Equal(UpdateChannel.Flatpak, StartupSelection.Updates(windows: true, flatpakId: "io.github.adoracion"));
        Assert.Equal(UpdateChannel.Flatpak, StartupSelection.Updates(windows: false, flatpakId: "io.github.adoracion"));
        Assert.Equal(UpdateChannel.Windows, StartupSelection.Updates(windows: true, flatpakId: null));
        Assert.Equal(UpdateChannel.Linux, StartupSelection.Updates(windows: false, flatpakId: ""));
    }

    private static IEngineAvailability Available(bool libVlc) => new Flag(libVlc);

    private sealed class Flag : IEngineAvailability
    {
        public Flag(bool available) => IsLibVlcAvailable = available;

        public bool IsLibVlcAvailable { get; }
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(Action tick)
        {
        }

        public void Stop()
        {
        }
    }
}
