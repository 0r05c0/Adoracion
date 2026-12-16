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
using Adoracion.Core.Updates;

namespace Adoracion.Core.Tests;

/// <summary>
/// A higher tag is an update. The check reports that and does not install.
/// </summary>
public class UpdateCheckTests
{
    private static readonly Uri Zip = new("https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.5/Adoracion-win-x64.zip");

    /// <summary>
    /// An older or equal tag is not an update. A higher tag is, including one that starts with v. A name is not a version.
    /// </summary>
    [Theory]
    [InlineData("0.0.0.3", "0.0.0.4", false)]
    [InlineData("0.0.0.4", "0.0.0.4", false)]
    [InlineData("0.0.0.5", "0.0.0.4", true)]
    [InlineData("v0.0.0.5", "0.0.0.4", true)]
    [InlineData("V0.0.0.5", "0.0.0.4", true)]
    [InlineData("nightly", "0.0.0.0", false)]
    public void Version_table_treats_a_higher_tag_as_an_update(string tag, string local, bool newer)
    {
        Assert.Equal(newer, ReleaseVersion.IsNewer(tag, Version.Parse(local)));
    }

    /// <summary>
    /// A source that throws is no update. The check still asked it.
    /// </summary>
    [Fact]
    public async Task Thrown_source_is_no_update()
    {
        var source = new ScriptedRelease(new AppRelease("v9.0.0.0", Zip), fail: true);
        var report = await new UpdateCheck(source).CheckAsync(new Version(0, 0, 0, 0), UpdateChannel.Windows);

        Assert.Equal(1, source.Calls);
        Assert.False(report.IsUpdate);
        Assert.False(report.CanApply);
        Assert.Null(report.Tag);
        Assert.Null(report.Package);
    }

    /// <summary>
    /// Linux and Flatpak both ask for the release, name a higher tag, and do not offer install.
    /// </summary>
    [Theory]
    [InlineData(UpdateChannel.Linux)]
    [InlineData(UpdateChannel.Flatpak)]
    public async Task Linux_and_flatpak_notify_without_apply(UpdateChannel channel)
    {
        var source = new ScriptedRelease(new AppRelease("v0.0.0.5", Zip));
        var report = await new UpdateCheck(source).CheckAsync(new Version(0, 0, 0, 4), channel);

        Assert.Equal(1, source.Calls);
        Assert.True(report.IsUpdate);
        Assert.False(report.CanApply);
        Assert.Equal("v0.0.0.5", report.Tag);
    }

    /// <summary>
    /// Windows offers the zip and still does not download it. The report is only data.
    /// </summary>
    [Fact]
    public async Task Windows_offers_apply_without_installing()
    {
        var source = new ScriptedRelease(new AppRelease("v0.0.0.5", Zip));
        var report = await new UpdateCheck(source).CheckAsync(new Version(0, 0, 0, 4), UpdateChannel.Windows);

        Assert.True(report.IsUpdate);
        Assert.True(report.CanApply);
        Assert.Equal(Zip, report.Package);
    }

    /// <summary>
    /// A newer Windows tag with no zip is a notice, not an install.
    /// </summary>
    [Fact]
    public async Task Windows_without_a_zip_does_not_offer_apply()
    {
        var source = new ScriptedRelease(new AppRelease("v0.0.0.5", null));
        var report = await new UpdateCheck(source).CheckAsync(new Version(0, 0, 0, 4), UpdateChannel.Windows);

        Assert.True(report.IsUpdate);
        Assert.False(report.CanApply);
        Assert.Null(report.Package);
    }

    private sealed class ScriptedRelease : IReleaseSource
    {
        private readonly AppRelease _release;
        private readonly bool _fail;

        public ScriptedRelease(AppRelease release, bool fail = false)
        {
            _release = release;
            _fail = fail;
        }

        public int Calls { get; private set; }

        public Task<AppRelease> GetLatestAsync()
        {
            Calls++;
            if (_fail)
                throw new InvalidOperationException("The release host did not answer.");

            return Task.FromResult(_release);
        }
    }
}
