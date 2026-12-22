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
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Infrastructure.Localization;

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

    /// <summary>
    /// The forward slider stores milliseconds. Cancel reloads the stored value, and an unreadable value returns to the default.
    /// </summary>
    [Fact]
    public void Crossfade_forward_is_stored_in_milliseconds()
    {
        var store = new FakeSettingsStore();
        var page = Page(store, null, available: true, EnginePlatform.Linux);

        Assert.Equal("Crossfade forward on next (ms)", page.CrossfadeForwardLabel);
        Assert.Equal(Crossfade.OpeningSkipMs, page.CrossfadeForwardMs);
        Assert.Equal("3000 ms", page.CrossfadeForwardText);
        Assert.Equal("missing", store.GetSetting(SettingKeys.CrossfadeForward, "missing"));

        page.CrossfadeForwardMs = 4500;
        Assert.Equal("4500", store.GetSetting(SettingKeys.CrossfadeForward, ""));
        Assert.Equal("4500 ms", page.CrossfadeForwardText);

        page.CrossfadeForwardMs = 50_000;
        Assert.Equal(Crossfade.ForwardMaximumMs, page.CrossfadeForwardMs);
        Assert.Equal("10000", store.GetSetting(SettingKeys.CrossfadeForward, ""));

        store.SetSetting(SettingKeys.CrossfadeForward, "nope");
        page.CancelCommand.Execute(null);
        Assert.Equal(Crossfade.OpeningSkipMs, page.CrossfadeForwardMs);
        Assert.Equal("nope", store.GetSetting(SettingKeys.CrossfadeForward, ""));

        store.SetSetting(SettingKeys.CrossfadeForward, "2500");
        page.CancelCommand.Execute(null);
        Assert.Equal(2500, page.CrossfadeForwardMs);
        page.SaveCommand.Execute(null);
        Assert.Equal("2500", store.GetSetting(SettingKeys.CrossfadeForward, ""));
    }

    /// <summary>
    /// The playback page lists every operator shortcut in the order the operator sees them.
    /// </summary>
    [Fact]
    public void Playback_page_lists_the_operator_shortcuts()
    {
        var page = Page(new FakeSettingsStore(), null, available: true, EnginePlatform.Linux);
        Assert.Equal("Keyboard Shortcuts (Hotkeys)", page.ShortcutsTitle);
        Assert.Equal("Key", page.ShortcutKeyHeader);
        Assert.Equal("Action", page.ShortcutActionHeader);
        Assert.Equal(
            [
                "Space|Play / Pause",
                "Esc|Stop playback / Clear search focus",
                "Ctrl + F|Focus the Library Search box",
                "Ctrl + S|Save the current playlist",
                "Ctrl + O|Open a saved playlist",
                "Up Arrow|Increase Volume",
                "Down Arrow|Decrease Volume",
                "Left Arrow|Seek backward 5 seconds",
                "Right Arrow|Seek forward 5 seconds"
            ],
            page.Shortcuts.Select(row => row.Key + "|" + row.Action).ToArray());
    }

    /// <summary>
    /// The shipped catalog translates the shortcut list into Spanish, including the five-second seek.
    /// </summary>
    [Fact]
    public void Shipped_catalog_translates_the_shortcut_list()
    {
        var catalog = LanguageCatalogLoader.Load(Path.Combine(RepositoryRoot(), "resources", "Languages.json"));
        var english = Page(new FakeSettingsStore(), new Translations(new FakeSettingsStore(), catalog), available: true, EnginePlatform.Linux);
        Assert.Equal("Keyboard Shortcuts (Hotkeys)", english.ShortcutsTitle);
        Assert.Equal("Seek forward 5 seconds", english.Shortcuts[8].Action);

        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.Language, "es");
        var page = Page(store, new Translations(store, catalog), available: true, EnginePlatform.Linux);

        Assert.Equal("Atajos de teclado", page.ShortcutsTitle);
        Assert.Equal("Tecla", page.ShortcutKeyHeader);
        Assert.Equal("Acción", page.ShortcutActionHeader);
        Assert.Equal("Espacio", page.Shortcuts[0].Key);
        Assert.Equal("Reproducir / Pausar", page.Shortcuts[0].Action);
        Assert.Equal("Ctrl + F", page.Shortcuts[2].Key);
        Assert.Equal("Enfocar el cuadro de búsqueda de la librería", page.Shortcuts[2].Action);
        Assert.Equal("Flecha izquierda", page.Shortcuts[7].Key);
        Assert.Equal("Retroceder 5 segundos", page.Shortcuts[7].Action);
        Assert.Equal("Avanzar 5 segundos", page.Shortcuts[8].Action);
    }

    /// <summary>
    /// A machine with 8 GB can turn the 720p cap on and off. The choice is stored.
    /// </summary>
    [Fact]
    public void Eight_gigabytes_can_toggle_the_720p_cap()
    {
        var store = new FakeSettingsStore();
        var eightGigabytes = 8L * 1024 * 1024 * 1024;
        var page = new GeneralSettingsViewModel(store, null, true, EnginePlatform.Linux, eightGigabytes);

        Assert.Equal("Caps engine video output at 720p", page.CapVideo720Label);
        Assert.True(page.CanChangeCapVideo720);
        Assert.False(page.CapVideo720);

        page.CapVideo720 = true;
        Assert.Equal("true", store.GetSetting(SettingKeys.CapVideo720, "false"));

        page.CapVideo720 = false;
        Assert.Equal("false", store.GetSetting(SettingKeys.CapVideo720, "false"));
    }

    /// <summary>
    /// The miniature starts shown, and turning the switch off is stored.
    /// </summary>
    [Fact]
    public void Miniature_switch_is_stored()
    {
        var store = new FakeSettingsStore();
        var page = new GeneralSettingsViewModel(store, null, true, EnginePlatform.Linux);

        Assert.Equal("Show the miniature preview", page.ShowMiniatureLabel);
        Assert.True(page.ShowMiniature);

        page.ShowMiniature = false;
        Assert.Equal("false", store.GetSetting(SettingKeys.ShowMiniature, "true"));

        page.ShowMiniature = true;
        Assert.Equal("true", store.GetSetting(SettingKeys.ShowMiniature, "true"));
    }

    /// <summary>
    /// A 4 GB machine shows the 720p cap checked and does not let the operator turn it off.
    /// </summary>
    [Fact]
    public void Four_gigabytes_keeps_the_720p_cap_checked_and_locked()
    {
        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.CapVideo720, "false");
        var fourGigabytes = 4L * 1024 * 1024 * 1024;
        var page = new GeneralSettingsViewModel(store, null, true, EnginePlatform.Linux, fourGigabytes);

        Assert.Equal("Caps engine video output at 720p", page.CapVideo720Label);
        Assert.False(page.CanChangeCapVideo720);
        Assert.True(page.CapVideo720);

        page.CapVideo720 = false;
        Assert.True(page.CapVideo720);
        Assert.Equal("false", store.GetSetting(SettingKeys.CapVideo720, "false"));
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
}
