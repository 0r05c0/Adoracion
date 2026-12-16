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
using System.Linq;
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The general settings page stores a selection when it changes and describes the media engine.
/// </summary>
public class GeneralSettingsViewModelTests
{
    /// <summary>
    /// Language, logging, crossfade, and the engine are stored when they change. The dropdown shows display names.
    /// Cancel reloads those stored values. A missing LibVLC choice is not erased by the Native fallback.
    /// </summary>
    [Fact]
    public void Each_selection_is_stored_when_it_changes()
    {
        var store = new FakeSettingsStore();
        var translations = new Translations(store, Catalog());
        var page = Page(store, translations, available: true, EnginePlatform.Windows);

        Assert.Equal("English", page.Languages.Single(option => option.Code == "en").Label);
        Assert.Equal("Español", page.Languages.Single(option => option.Code == "es").Label);
        Assert.Equal("en", store.GetSetting(SettingKeys.Language, "en"));

        page.SelectedLanguage = page.Languages.Single(option => option.Code == "es");
        page.Logging = true;
        page.Crossfade = true;
        page.SelectedEngine = page.Engines.Single(option => option.Value == EngineChoice.LibVlcSetting);

        Assert.Equal("es", page.Language);
        Assert.Equal("es", store.GetSetting(SettingKeys.Language, "en"));
        Assert.Equal("es", translations.Language);
        Assert.Equal("true", store.GetSetting(SettingKeys.Logging, "false"));
        Assert.Equal("true", store.GetSetting(SettingKeys.Crossfade, "false"));
        Assert.Equal(EngineChoice.LibVlcSetting, store.GetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting));

        page.CancelCommand.Execute(null);

        Assert.Equal("es", page.Language);
        Assert.True(page.Logging);
        Assert.True(page.Crossfade);
        Assert.Equal(EngineChoice.LibVlcSetting, page.SelectedEngine!.Value);
        page.SaveCommand.Execute(null);
        Assert.Equal(EngineChoice.LibVlcSetting, store.GetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting));
    }

    /// <summary>
    /// Native stays enabled. LibVLC is enabled only when detection finds it, with a reason for each host when it does not.
    /// A saved LibVLC choice shows Native and stays stored when LibVLC is missing.
    /// </summary>
    [Fact]
    public void Engine_dropdown_follows_detection()
    {
        var nativeOnly = Page(new FakeSettingsStore(), null, available: false, EnginePlatform.Windows);
        Assert.True(nativeOnly.Engines[0].Enabled);
        Assert.False(nativeOnly.LibVlcEnabled);
        Assert.Equal(EngineChoice.NativeSetting, nativeOnly.SelectedEngine!.Value);
        Assert.Equal(GeneralSettingsViewModel.WindowsLibVlcReason, nativeOnly.LibVlcReason);
        Assert.Equal("docs/media-engines.md", nativeOnly.EngineDocumentPath);

        var found = Page(new FakeSettingsStore(), null, available: true, EnginePlatform.Linux);
        Assert.True(found.LibVlcEnabled);
        Assert.Equal(string.Empty, found.LibVlcReason);
        Assert.Equal("Native (GStreamer)", found.NativeLabel);

        var linux = Page(new FakeSettingsStore(), null, available: false, EnginePlatform.Linux);
        Assert.Equal(GeneralSettingsViewModel.LinuxLibVlcReason, linux.LibVlcReason);
        Assert.False(linux.Engines.Single(option => option.Value == EngineChoice.LibVlcSetting).Enabled);

        var flatpak = Page(new FakeSettingsStore(), null, available: false, EnginePlatform.Flatpak);
        Assert.Equal(GeneralSettingsViewModel.FlatpakLibVlcReason, flatpak.LibVlcReason);
        Assert.Equal("Native (GStreamer)", flatpak.NativeLabel);

        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.MediaEngine, EngineChoice.LibVlcSetting);
        var missing = Page(store, null, available: false, EnginePlatform.Windows);
        Assert.Equal(EngineChoice.NativeSetting, missing.SelectedEngine!.Value);
        missing.SaveCommand.Execute(null);
        Assert.Equal(EngineChoice.LibVlcSetting, store.GetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting));
    }

    private static GeneralSettingsViewModel Page(
        FakeSettingsStore store,
        Translations? translations,
        bool available,
        EnginePlatform platform) =>
        new(store, translations, available, platform);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalog() =>
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string> { ["__displayName"] = "English" },
            ["es"] = new Dictionary<string, string> { ["__displayName"] = "Español" }
        };
}
