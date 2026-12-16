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

using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Infrastructure.Engines;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks engine selection without starting an engine.
/// </summary>
public class EngineChoiceTests
{
    /// <summary>
    /// Native is the default, LibVLC is offered only when detection finds it, and Flatpak hides it.
    /// </summary>
    [Fact]
    public void Detection_chooses_native_or_libvlc()
    {
        var nativeOnly = new EngineChoice(new FakeSettingsStore(), Available(false));
        Assert.Equal(MediaEngineKind.Native, nativeOnly.Active);
        Assert.False(nativeOnly.OfferLibVlc);

        var found = new EngineChoice(new FakeSettingsStore(), Available(true));
        Assert.True(found.OfferLibVlc);
        Assert.Equal(MediaEngineKind.Native, found.Active);

        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.MediaEngine, EngineChoice.LibVlcSetting);
        var selected = new EngineChoice(settings, Available(true));
        Assert.Equal(MediaEngineKind.LibVlc, selected.Active);

        var flatpak = new InstalledEngineAvailability("app", "windows", _ => "com.adoracion.App", _ => true);
        Assert.False(flatpak.IsLibVlcAvailable);
        var fallback = new EngineChoice(settings, flatpak);
        Assert.Equal(MediaEngineKind.Native, fallback.Active);
        Assert.Equal(EngineChoice.LibVlcSetting, fallback.Saved);
    }

    /// <summary>
    /// Windows looks for both libraries beside the app. A folder without them does not count. Linux looks for the system library.
    /// </summary>
    [Fact]
    public void Windows_libraries_and_linux_library_are_detected()
    {
        var arch = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture
            == System.Runtime.InteropServices.Architecture.X86
            ? "win-x86"
            : "win-x64";
        var windows = new InstalledEngineAvailability(
            "app",
            "windows",
            _ => null,
            path =>
            {
                var normalized = path.Replace('\\', '/');
                return normalized.EndsWith($"app/libvlc/{arch}/libvlc.dll", StringComparison.Ordinal)
                    || normalized.EndsWith($"app/libvlc/{arch}/libvlccore.dll", StringComparison.Ordinal);
            });
        Assert.True(windows.IsLibVlcAvailable);

        var folderOnly = new InstalledEngineAvailability(
            "app",
            "windows",
            _ => null,
            path => path.Replace('\\', '/').EndsWith("app/libvlc", StringComparison.Ordinal));
        Assert.False(folderOnly.IsLibVlcAvailable);

        var missing = new InstalledEngineAvailability("app", "windows", _ => null, _ => false);
        Assert.False(missing.IsLibVlcAvailable);

        var linux = new InstalledEngineAvailability(
            "app",
            "linux",
            _ => null,
            path => path == "/usr/lib/x86_64-linux-gnu/libvlc.so.5");
        Assert.True(linux.IsLibVlcAvailable);

        var arm = new InstalledEngineAvailability(
            "app",
            "linux",
            _ => null,
            path => path == "/usr/lib/aarch64-linux-gnu/libvlc.so.5");
        Assert.True(arm.IsLibVlcAvailable);

        var linked = new InstalledEngineAvailability(
            "app",
            "linux",
            _ => null,
            _ => false,
            name => name == "libvlc.so.5");
        Assert.True(linked.IsLibVlcAvailable);

        var flatpakLinked = new InstalledEngineAvailability(
            "app",
            "linux",
            _ => "com.adoracion.App",
            _ => false,
            _ => true);
        Assert.False(flatpakLinked.IsLibVlcAvailable);
    }

    /// <summary>
    /// An extension outside the active engine list suggests LibVLC.
    /// </summary>
    [Fact]
    public void Unsupported_extension_suggests_libvlc()
    {
        var choice = new EngineChoice(new FakeSettingsStore(), Available(false));
        var supported = new[] { ".mp4", ".mp3" };

        Assert.Null(choice.UnsupportedMessage("hymn.mp4", supported));
        Assert.Equal(EngineChoice.TryLibVlcMessage, choice.UnsupportedMessage("clip.webm", supported));
        Assert.Null(choice.UnsupportedMessage("notes.txt", supported));
    }

    /// <summary>
    /// The desktop project references the LGPL LibVLC package only for win-x64.
    /// </summary>
    [Fact]
    public void Libvlc_package_is_lgpl_and_windows_only()
    {
        var root = FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Adoracion.App.csproj"));
        Assert.DoesNotContain("VideoLAN.LibVLC.Windows.GPL", project, StringComparison.Ordinal);
        Assert.Contains("VideoLAN.LibVLC.Windows", project, StringComparison.Ordinal);
        Assert.Contains("'$(RuntimeIdentifier)' == 'win-x64'", project, StringComparison.Ordinal);
    }

    private static IEngineAvailability Available(bool available) => new FakeAvailability(available);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }

    private sealed class FakeAvailability(bool available) : IEngineAvailability
    {
        public bool IsLibVlcAvailable => available;
    }
}
