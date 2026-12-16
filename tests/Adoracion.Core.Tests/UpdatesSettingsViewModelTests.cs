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
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Core.Updates;
using Adoracion.Infrastructure.Localization;

namespace Adoracion.Core.Tests;

/// <summary>
/// The updates page reports a newer tag. Install runs only after that, and only when Windows offers it.
/// </summary>
public class UpdatesSettingsViewModelTests
{
    private static readonly Uri Zip = new("https://github.com/0r05c0/Experimental-adoracion/releases/download/v0.0.0.5/Adoracion-win-x64.zip");

    /// <summary>
    /// A Windows check shows the install button and does not call the installer.
    /// </summary>
    [Fact]
    public async Task Windows_check_offers_install_and_does_not_call_it()
    {
        var installer = new RecordingInstaller();
        var page = Page(UpdateChannel.Windows, "v0.0.0.5", installer);

        await page.CheckCommand.ExecuteAsync(null);

        Assert.Equal("New version v0.0.0.5 is available.", page.StatusText);
        Assert.True(page.ShowInstall);
        Assert.False(page.ShowReleaseLink);
        Assert.False(page.ShowFlatpakNote);
        Assert.Equal(0, installer.Calls);
    }

    /// <summary>
    /// Linux names the tag and links the release. There is no install button.
    /// </summary>
    [Fact]
    public async Task Linux_check_links_the_tag()
    {
        var page = Page(UpdateChannel.Linux, "v0.0.0.5", installer: null);

        await page.CheckCommand.ExecuteAsync(null);

        Assert.Equal("New version v0.0.0.5 is available.", page.StatusText);
        Assert.False(page.ShowInstall);
        Assert.False(page.ShowFlatpakNote);
        Assert.True(page.ShowReleaseLink);
        Assert.Equal("v0.0.0.5", page.ReleaseLinkText);
        Assert.Equal(ReleaseCatalog.Page("v0.0.0.5"), page.ReleaseAddress);
    }

    /// <summary>
    /// Flatpak names the tag, links the release, and says Flatpak installs it.
    /// </summary>
    [Fact]
    public async Task Flatpak_check_names_the_tag_and_says_flatpak_installs()
    {
        var installer = new RecordingInstaller();
        var page = Page(UpdateChannel.Flatpak, "v0.0.0.5", installer);

        await page.CheckCommand.ExecuteAsync(null);

        Assert.Equal("New version v0.0.0.5 is available.", page.StatusText);
        Assert.Equal("Flatpak installs this update.", page.FlatpakText);
        Assert.True(page.ShowFlatpakNote);
        Assert.True(page.ShowReleaseLink);
        Assert.False(page.ShowInstall);
        Assert.Equal(0, installer.Calls);
    }

    /// <summary>
    /// The same tag is not an update.
    /// </summary>
    [Fact]
    public async Task Equal_tag_says_there_is_no_update()
    {
        var page = Page(UpdateChannel.Windows, "v0.0.0.4", new RecordingInstaller());

        await page.CheckCommand.ExecuteAsync(null);

        Assert.Equal("No new version available.", page.StatusText);
        Assert.False(page.ShowInstall);
    }

    /// <summary>
    /// Install is the only call that reaches the installer, and it reports download progress.
    /// </summary>
    [Fact]
    public async Task Install_calls_the_installer_after_the_check()
    {
        var installer = new RecordingInstaller();
        var page = Page(UpdateChannel.Windows, "v0.0.0.5", installer);
        await page.CheckCommand.ExecuteAsync(null);

        await page.InstallCommand.ExecuteAsync(null);

        Assert.Equal(1, installer.Calls);
        Assert.Equal(Zip, installer.Package);
        Assert.Equal(100, page.Progress);
        Assert.Equal("Installing update and restarting...", page.StatusText);
        Assert.True(page.ShowProgress);
    }

    /// <summary>
    /// The shipped language file has the update strings in English and Spanish.
    /// </summary>
    [Fact]
    public void Shipped_catalog_has_the_update_strings()
    {
        var catalog = LanguageCatalogLoader.Load(Path.Combine(RepositoryRoot(), "resources", "Languages.json"));
        var english = new Translations(new FakeSettingsStore(), catalog);
        var spanishSettings = new FakeSettingsStore();
        spanishSettings.SetSetting(SettingKeys.Language, "es");
        var spanish = new Translations(spanishSettings, catalog);

        Assert.Equal("Check for Updates", english.GetString("Section_Updates_Title", "missing"));
        Assert.Equal("New version {0} is available.", english.GetString("Status_UpdateAvailable", "missing"));
        Assert.Equal("Buscar actualizaciones", spanish.GetString("Section_Updates_Title", "missing"));
        Assert.Equal("Flatpak instala esta actualización.", spanish.GetString("Status_FlatpakInstall", "missing"));
    }

    private static UpdatesSettingsViewModel Page(UpdateChannel channel, string tag, IUpdateInstaller? installer)
    {
        var source = new FixedRelease(new AppRelease(tag, Zip));
        return new UpdatesSettingsViewModel(
            new UpdateCheck(source),
            channel,
            local: new Version(0, 0, 0, 4),
            installer: installer);
    }

    private static string RepositoryRoot()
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

    private sealed class FixedRelease : IReleaseSource
    {
        private readonly AppRelease _release;

        public FixedRelease(AppRelease release) => _release = release;

        public Task<AppRelease> GetLatestAsync() => Task.FromResult(_release);
    }

    private sealed class RecordingInstaller : IUpdateInstaller
    {
        public int Calls { get; private set; }

        public Uri? Package { get; private set; }

        public Task InstallAsync(Uri packageUrl, IProgress<int>? progress)
        {
            Calls++;
            Package = packageUrl;
            progress?.Report(100);
            return Task.CompletedTask;
        }
    }
}
