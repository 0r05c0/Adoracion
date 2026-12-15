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
using System.IO;
using System.Linq;
using Adoracion.Core.Interfaces;
using Adoracion.Infrastructure.DependencyInjection;
using Adoracion.Infrastructure.Engines;
using Adoracion.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks that playback stays behind the core port.
/// </summary>
public class PlaybackPortTests
{
    /// <summary>
    /// Core does not compile against the UI toolkit, LibVLC, or SQLite.
    /// </summary>
    [Fact]
    public void Core_does_not_reference_ui_engines_or_sqlite()
    {
        var names = typeof(IPlaybackService).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .Where(name => name is not null)
            .ToArray();

        Assert.DoesNotContain(names, name => IsForbiddenReference(name!));
    }

    /// <summary>
    /// Callers resolve the port. The concrete adapter is not registered for the UI to fetch.
    /// </summary>
    [Fact]
    public void Callers_resolve_the_playback_port()
    {
        var services = new ServiceCollection();
        services.AddAdoracionInfrastructure();
        using var provider = services.BuildServiceProvider();

        var playback = provider.GetRequiredService<IPlaybackService>();

        Assert.IsType<EnginePlayback>(playback);
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<PlaybackService>());
    }

    /// <summary>
    /// Engine libraries stay in the adapter and the interim video view.
    /// </summary>
    [Fact]
    public void LibVlc_types_stay_inside_the_adapter_and_video_view()
    {
        var root = FindRepositoryRoot();
        var sources = Directory
            .GetFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase));

        foreach (var path in sources)
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            var text = File.ReadAllText(path);
            Assert.DoesNotContain("--vout=direct3d11", text, StringComparison.Ordinal);
            if (!IsMediaFoundationAdapter(relative))
            {
                Assert.DoesNotContain("using Vortice", text, StringComparison.Ordinal);
                Assert.DoesNotContain("Vortice.MediaFoundation", text, StringComparison.Ordinal);
                Assert.DoesNotContain("libgstreamer", text, StringComparison.Ordinal);
            }

            if (IsEngineBoundary(relative))
                continue;

            Assert.DoesNotContain("using LibVLCSharp", text, StringComparison.Ordinal);
            Assert.DoesNotContain("clr-namespace:LibVLCSharp", text, StringComparison.Ordinal);
            Assert.DoesNotContain(".MediaPlayer", text, StringComparison.Ordinal);
        }
    }

    private static bool IsForbiddenReference(string name) =>
        name.StartsWith("LibVLCSharp", StringComparison.Ordinal)
        || name.StartsWith("Avalonia", StringComparison.Ordinal)
        || name.StartsWith("Vortice", StringComparison.Ordinal)
        || name.StartsWith("GStreamer", StringComparison.Ordinal)
        || name.Equals("Microsoft.Data.Sqlite", StringComparison.Ordinal);

    private static bool IsMediaFoundationAdapter(string relativePath) =>
        relativePath.Equals("src/Adoracion.Infrastructure/Engines/MediaFoundationPlayback.cs", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals("src/Adoracion.Infrastructure/Engines/MediaFoundationAudio.cs", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals("src/Adoracion.Infrastructure/Engines/MediaFoundationLevelTap.cs", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals("src/Adoracion.Infrastructure/Engines/GStreamerPlayback.cs", StringComparison.OrdinalIgnoreCase);

    private static bool IsEngineBoundary(string relativePath) =>
        relativePath.Equals("src/Adoracion.Infrastructure/Services/PlaybackService.cs", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals("src/Adoracion.Infrastructure/Engines/LibVlcLibrary.cs", StringComparison.OrdinalIgnoreCase);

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
}
