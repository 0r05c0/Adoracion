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
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Core.Updates;

namespace Adoracion.Core.Tests;

/// <summary>
/// The settings sidebar order and the page shown for the selection.
/// </summary>
public class SettingsViewModelTests
{
    /// <summary>
    /// The ten pages stay in table order. The first page is selected, and the content follows the selection.
    /// </summary>
    [Fact]
    public void Pages_start_on_folders_and_follow_the_selection()
    {
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Language, "es");
        var catalog = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string> { ["Nav_ScreenSelection"] = "Selección de Pantalla" }
        };
        var general = new GeneralSettingsViewModel(settings, new Translations(settings, catalog), false, EnginePlatform.Linux);
        var viewModel = new SettingsViewModel(new Translations(settings, catalog), general);

        Assert.Equal(
            new[] { "folders", "language", "playback", "remote", "screen", "appearance", "text", "wallpaper", "updates", "about" },
            viewModel.Pages.Select(page => page.Id).ToArray());
        Assert.Same(viewModel.Pages[0], viewModel.SelectedPage);
        Assert.Equal("Media Folders", Page(viewModel).Title);

        viewModel.SelectedPage = viewModel.Pages[1];
        viewModel.ShowPage("folders");
        Assert.Equal("folders", viewModel.SelectedPage!.Id);
        viewModel.ShowPage("missing");
        Assert.Equal("folders", viewModel.SelectedPage.Id);

        viewModel.SelectedPage = viewModel.Pages[4];
        Assert.Equal("Selección de Pantalla", Page(viewModel).Title);
        Assert.Equal("Coming soon", Page(viewModel).Description);

        viewModel.SelectedPage = viewModel.Pages[2];
        var playback = Assert.IsType<PlaybackSettingsPage>(viewModel.CurrentPage);
        Assert.Same(general, playback.Settings);
        Assert.Equal("Playback", playback.Settings.PlaybackTitle);

        var about = new AboutSettingsViewModel(version: "1.0.0");
        var withAbout = new SettingsViewModel(about: about);
        withAbout.SelectedPage = withAbout.Pages.Single(page => page.Id == "about");
        Assert.Same(about, withAbout.CurrentPage);

        var updates = new UpdatesSettingsViewModel(
            new UpdateCheck(new SilentRelease()),
            UpdateChannel.Linux,
            local: new Version(0, 0, 0, 0));
        var withUpdates = new SettingsViewModel(updates: updates);
        withUpdates.SelectedPage = withUpdates.Pages.Single(page => page.Id == "updates");
        Assert.Same(updates, withUpdates.CurrentPage);

        var text = new TextWallpaperViewModel(settings);
        var withText = new SettingsViewModel(text: text);
        var wallpaper = withText.Pages.Single(page => page.Id == "wallpaper");
        Assert.Equal("ImageIcon", wallpaper.IconKey);
        Assert.Equal("Wallpaper", wallpaper.Title);
        Assert.Equal("PaletteIcon", withText.Pages.Single(page => page.Id == "text").IconKey);
        withText.SelectedPage = wallpaper;
        Assert.Same(text, Assert.IsType<WallpaperSettingsPage>(withText.CurrentPage).Settings);
    }

    private static PlaceholderPageViewModel Page(SettingsViewModel viewModel) =>
        Assert.IsType<PlaceholderPageViewModel>(viewModel.CurrentPage);

    private sealed class SilentRelease : IReleaseSource
    {
        public Task<AppRelease> GetLatestAsync() => Task.FromResult(new AppRelease("v0.0.0.0", null));
    }
}
