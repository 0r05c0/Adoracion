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

using System.Collections.Generic;
using System.IO;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Displays;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Core.Themes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The screen page and the theme page. Displays, catalogs, and the applier are fakes.
/// </summary>
public class DisplayThemeSettingsTests
{
    /// <summary>
    /// Two screens persist the chosen id. One screen disables the dropdown. A missing id shows the fallback and stays stored.
    /// </summary>
    [Fact]
    public void Screen_choice_persists_disables_for_one_screen_and_falls_back_when_the_id_is_missing()
    {
        var store = new FakeSettingsStore();
        var primary = Screen("primary", primary: true, x: 0);
        var projector = Screen("projector", primary: false, x: 1920);
        var two = new ScreenSettingsViewModel(store, new FakeLayout(primary, projector));

        Assert.True(two.CanChoose);
        Assert.Equal(string.Empty, two.SingleScreenTip);
        Assert.Equal("primary (Primary)", two.Screens.Single(screen => screen.Id == "primary").Label);
        Assert.Equal("projector (Secondary)", two.Screens.Single(screen => screen.Id == "projector").Label);
        Assert.Equal("projector", two.Selected!.Id);
        two.Selected = two.Screens.Single(screen => screen.Id == "primary");
        Assert.Equal("primary", store.GetSetting(SettingKeys.SelectedScreen));

        store.SetSetting(SettingKeys.SelectedScreen, "gone");
        var missing = new ScreenSettingsViewModel(store, new FakeLayout(primary, projector));
        Assert.Equal("projector", missing.Selected!.Id);
        Assert.Equal("gone", store.GetSetting(SettingKeys.SelectedScreen));

        var one = new ScreenSettingsViewModel(store, new FakeLayout(primary));
        Assert.False(one.CanChoose);
        Assert.Equal(ScreenSettingsViewModel.SingleScreenMessage, one.SingleScreenTip);
        Assert.Equal("primary", one.Selected!.Id);
        Assert.Equal("gone", store.GetSetting(SettingKeys.SelectedScreen));
    }

    /// <summary>
    /// The dropdown follows the mode. Mode cards follow the theme. Apply saves only when it succeeds.
    /// Switching mode keeps a two-mode theme and resets a one-mode theme to the built-in theme.
    /// </summary>
    [Fact]
    public void Theme_dropdown_modes_and_apply_follow_the_catalog()
    {
        var store = new FakeSettingsStore();
        var applier = new ScriptedApplier();
        var catalog = Catalog();
        var page = Page(store, applier, catalog);

        Assert.Equal(new[] { "default", "Ocean", "Ember" }, page.Themes.Select(theme => theme.Name));
        Assert.True(page.LightEnabled);
        Assert.True(page.DarkEnabled);
        Assert.Equal("Ada", page.Themes.Single(theme => theme.Name == "Ocean").Author);

        page.SelectedTheme = page.Themes.Single(theme => theme.Name == "Ocean");
        Assert.True(applier.Last!.Applied);
        Assert.Equal("ocean-dark.axaml", applier.Last.Choice.CustomFile);
        Assert.Equal("Ocean", store.GetSetting(SettingKeys.ThemeName));
        Assert.Equal("Dark", store.GetSetting(SettingKeys.ThemeMode));
        Assert.True(page.LightEnabled);
        Assert.True(page.DarkEnabled);

        page.ChooseLightCommand.Execute(null);
        Assert.Equal(ThemeMode.Light, page.Mode);
        Assert.Equal("Ocean", page.SelectedTheme!.Name);
        Assert.Equal(new[] { "default", "Ocean" }, page.Themes.Select(theme => theme.Name));
        Assert.Equal("ocean-light.axaml", applier.Last.Choice.CustomFile);
        Assert.Equal("Light", store.GetSetting(SettingKeys.ThemeMode));

        page.ChooseDarkCommand.Execute(null);
        page.SelectedTheme = page.Themes.Single(theme => theme.Name == "Ember");
        Assert.False(page.LightEnabled);
        Assert.True(page.DarkEnabled);

        page.ChooseLightCommand.Execute(null);
        Assert.Equal(ThemeMode.Light, page.Mode);
        Assert.Equal("default", page.SelectedTheme!.Name);
        Assert.Null(applier.Last.Choice.CustomFile);
        Assert.Equal("default", store.GetSetting(SettingKeys.ThemeName));
        Assert.Equal("Light", store.GetSetting(SettingKeys.ThemeMode));

        page.ChooseDarkCommand.Execute(null);
        page.SelectedTheme = page.Themes.Single(theme => theme.Name == "Ocean");
        applier.Succeed = false;
        page.SelectedTheme = page.Themes.Single(theme => theme.Name == "Ember");
        Assert.Equal("Ocean", page.SelectedTheme!.Name);
        Assert.Equal(ThemeMode.Dark, page.Mode);
        Assert.Equal("Ocean", store.GetSetting(SettingKeys.ThemeName));
        Assert.Equal("Dark", store.GetSetting(SettingKeys.ThemeMode));
    }

    /// <summary>
    /// Refresh shows a theme that appeared on disk. Open folder creates the directory and reveals it.
    /// </summary>
    [Fact]
    public void Refresh_sees_a_new_theme_and_open_folder_reveals_the_created_directory()
    {
        var root = Path.Combine(Path.GetTempPath(), "adoracion-themes-" + Guid.NewGuid().ToString("N"));
        var folder = Path.Combine(root, "Themes");
        var reveal = new RecordingReveal();
        var items = Catalog();
        var page = new AppearanceSettingsViewModel(
            new FakeSettingsStore(),
            new ScriptedApplier(),
            reveal,
            folder,
            () => items);

        items = items.Append(new ThemeManifest("Moss", "Bea", ThemeMode.Dark, "moss-dark.axaml")).ToArray();
        page.RefreshCommand.Execute(null);
        Assert.Contains(page.Themes, theme => theme.Name == "Moss");

        Assert.False(Directory.Exists(folder));
        page.OpenFolderCommand.Execute(null);
        Assert.True(Directory.Exists(folder));
        Assert.Equal(folder, reveal.Last);

        Directory.Delete(root, recursive: true);
    }

    private static AppearanceSettingsViewModel Page(FakeSettingsStore store, ScriptedApplier applier, IReadOnlyList<ThemeManifest> catalog) =>
        new(store, applier, new RecordingReveal(), Path.GetTempPath(), () => catalog);

    private static IReadOnlyList<ThemeManifest> Catalog() =>
    [
        new ThemeManifest("Ocean", "Ada", ThemeMode.Dark, "ocean-dark.axaml"),
        new ThemeManifest("Ocean", "Ada", ThemeMode.Light, "ocean-light.axaml"),
        new ThemeManifest("Ember", "Ada", ThemeMode.Dark, "ember-dark.axaml")
    ];

    private static DisplayScreen Screen(string id, bool primary, int x) =>
        new(id, x, 0, 1920, 1080, x, 0, 1920, 1040, primary, 1);

    private sealed class FakeLayout : IDisplayLayout
    {
        public FakeLayout(params DisplayScreen[] screens)
        {
            Screens = screens;
        }

        public IReadOnlyList<DisplayScreen> Screens { get; }

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public void RequestScreenDetails()
        {
        }
    }

    private sealed class ScriptedApplier : IThemeApplier
    {
        public bool Succeed { get; set; } = true;

        public AppliedChoice? Last { get; private set; }

        public ThemeApplyResult Apply(ThemeChoice choice)
        {
            Last = new AppliedChoice(choice, Succeed);
            return new ThemeApplyResult(Succeed, Succeed ? null : "failed");
        }
    }

    private sealed record AppliedChoice(ThemeChoice Choice, bool Applied);

    private sealed class RecordingReveal : IFileReveal
    {
        public string? Last { get; private set; }

        public void Reveal(string path) => Last = path;
    }
}
