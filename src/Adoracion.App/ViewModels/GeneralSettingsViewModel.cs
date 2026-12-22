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
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.Core.Input;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using PlaybackCrossfade = Adoracion.Core.Playback.Crossfade;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// Where the media-engine dropdown is running. Flatpak never offers LibVLC.
/// </summary>
public enum EnginePlatform
{
    /// <summary>Windows, native engine Media Foundation.</summary>
    Windows,

    /// <summary>Linux, native engine GStreamer.</summary>
    Linux,

    /// <summary>A Flatpak build. LibVLC is not in this build.</summary>
    Flatpak
}

/// <summary>
/// One row in the media-engine dropdown.
/// </summary>
public sealed class EngineOption
{
    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="value">The stored engine id.</param>
    /// <param name="label">The text in the dropdown.</param>
    /// <param name="enabled">Whether the operator can choose it.</param>
    public EngineOption(string value, string label, bool enabled)
    {
        Value = value;
        Label = label;
        Enabled = enabled;
    }

    /// <summary>Gets the stored engine id.</summary>
    public string Value { get; }

    /// <summary>Gets the dropdown text.</summary>
    public string Label { get; }

    /// <summary>Gets whether the operator can choose this engine.</summary>
    public bool Enabled { get; }
}

/// <summary>
/// One language in the settings dropdown. The stored value is the code. The label is the display name.
/// </summary>
public sealed class LanguageOption
{
    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="code">The language code stored in settings.</param>
    /// <param name="label">The name shown in the dropdown.</param>
    public LanguageOption(string code, string label)
    {
        Code = code;
        Label = label;
    }

    /// <summary>Gets the language code stored in settings.</summary>
    public string Code { get; }

    /// <summary>Gets the dropdown text.</summary>
    public string Label { get; }
}

/// <summary>
/// One row in the playback shortcut list.
/// </summary>
public sealed class ShortcutHint
{
    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="key">The keys the operator presses.</param>
    /// <param name="action">What those keys do.</param>
    public ShortcutHint(string key, string action)
    {
        Key = key;
        Action = action;
    }

    /// <summary>Gets the keys the operator presses.</summary>
    public string Key { get; }

    /// <summary>Gets what those keys do.</summary>
    public string Action { get; }
}

/// <summary>
/// Language, logging, crossfade, the 720p engine cap, the forward skip on next, the media engine, and the operator shortcuts. A change is stored immediately, as in v1.
/// </summary>
public partial class GeneralSettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Gets the Windows reason shown when LibVLC is missing.</summary>
    public const string WindowsLibVlcReason = "Rerun the installer and add the \"LibVLC engine\" component.";

    /// <summary>Gets the Linux reason shown when LibVLC is missing.</summary>
    public const string LinuxLibVlcReason = "Install LibVLC with the steps in docs/media-engines.md.";

    /// <summary>Gets the Flatpak reason. LibVLC is not in that build.</summary>
    public const string FlatpakLibVlcReason = "LibVLC is not available in this build.";

    /// <summary>Gets the document the LibVLC note links to.</summary>
    public const string EngineDocument = "docs/media-engines.md";

    private readonly ISettingsStore _settings;
    private readonly Translations? _translations;
    private readonly bool _libVlcAvailable;
    private readonly LanguageWatch _languageWatch;
    private readonly long _availableBytes;
    private bool _loading = true;

    /// <summary>
    /// Loads the saved values. A saved LibVLC choice shows Native when LibVLC is missing, and the stored value stays.
    /// </summary>
    /// <param name="settings">The settings store.</param>
    /// <param name="translations">The language catalog. Tests may omit it.</param>
    /// <param name="libVlcAvailable">Whether story 15 found LibVLC.</param>
    /// <param name="platform">Which native engine and which missing-LibVLC reason to show.</param>
    /// <param name="availableBytes">The bytes available to the process. Tests pass this. The app reads the runtime.</param>
    public GeneralSettingsViewModel(
        ISettingsStore settings,
        Translations? translations,
        bool libVlcAvailable,
        EnginePlatform platform,
        long? availableBytes = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _translations = translations;
        _libVlcAvailable = libVlcAvailable;
        _availableBytes = availableBytes ?? ImageMemoryBudget.AvailableBytes();
        Platform = platform;
        NativeLabel = platform == EnginePlatform.Windows
            ? "Native (Media Foundation)"
            : "Native (GStreamer)";
        LibVlcReason = libVlcAvailable ? string.Empty : Reason(platform);
        Engines = new[]
        {
            new EngineOption(EngineChoice.NativeSetting, NativeLabel, enabled: true),
            new EngineOption(EngineChoice.LibVlcSetting, "LibVLC", libVlcAvailable)
        };
        Languages = translations is null
            ? new[] { new LanguageOption(Translations.DefaultLanguage, "EN") }
            : translations.Languages.Select(code => new LanguageOption(code, translations.NameOf(code))).ToArray();
        EngineDocumentUri = new Uri("https://github.com/0r05c0/Experimental-adoracion/blob/master/docs/media-engines.md");
        Load();
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Text("Section_Language_Title", "Language");

    /// <summary>Gets the page description.</summary>
    public string Description => Text("Section_Language_Description", "Choose your preferred language.");

    /// <summary>Gets the playback page title.</summary>
    public string PlaybackTitle => Text("Section_Playback_Title", "Playback");

    /// <summary>Gets the playback page description.</summary>
    public string PlaybackDescription => Text("Section_Playback_Description", "Logging, crossfade, and the media engine.");

    /// <summary>Gets the language field label.</summary>
    public string LanguageLabel => Text("Label_Language", "Language");

    /// <summary>Gets the logging switch label.</summary>
    public string LoggingLabel => Text("Checkbox_Logging", "Enable logging");

    /// <summary>Gets the crossfade switch label.</summary>
    public string CrossfadeLabel => Text("Checkbox_Crossfade", "Crossfade");

    /// <summary>Gets the 720p engine-cap switch label.</summary>
    public string CapVideo720Label => Text("Checkbox_CapVideo720", "Caps engine video output at 720p");

    /// <summary>Gets the miniature switch label.</summary>
    public string ShowMiniatureLabel => Text("Checkbox_ShowMiniature", "Show the miniature preview");

    /// <summary>Gets whether the operator can turn the 720p cap off. A machine under 5 GB keeps it on.</summary>
    public bool CanChangeCapVideo720 => !VideoMemoryBudget.IsLocked(_availableBytes);

    /// <summary>Gets the label for the forward skip on next, in milliseconds.</summary>
    public string CrossfadeForwardLabel => Text("Label_CrossfadeForward", "Crossfade forward on next (ms)");

    /// <summary>Gets the forward skip as milliseconds, for the value beside the slider.</summary>
    public string CrossfadeForwardText =>
        ((long)Math.Round(CrossfadeForwardMs)).ToString(CultureInfo.InvariantCulture) + " ms";

    /// <summary>Gets the engine field label.</summary>
    public string EngineLabel => Text("Label_MediaEngine", "Media engine");

    /// <summary>Gets the save button text.</summary>
    public string SaveText => Text("Button_Save", "Save");

    /// <summary>Gets the cancel button text.</summary>
    public string CancelText => Text("Button_Cancel", "Cancel");

    /// <summary>Gets the heading above the shortcut list.</summary>
    public string ShortcutsTitle => Text("Section_Shortcuts_Title", "Keyboard Shortcuts (Hotkeys)");

    /// <summary>Gets the shortcut column heading.</summary>
    public string ShortcutKeyHeader => Text("Column_ShortcutKey", "Key");

    /// <summary>Gets the action column heading.</summary>
    public string ShortcutActionHeader => Text("Column_ShortcutAction", "Action");

    /// <summary>Gets the operator shortcuts, in the order they run.</summary>
    public IReadOnlyList<ShortcutHint> Shortcuts =>
        HotkeyMap.Shortcuts.Select(shortcut => new ShortcutHint(KeyText(shortcut), ActionText(shortcut.Match))).ToArray();

    /// <summary>Gets the address of the media-engine document.</summary>
    public Uri EngineDocumentUri { get; }

    /// <summary>Gets the platform used for the native name and the LibVLC reason.</summary>
    public EnginePlatform Platform { get; }

    /// <summary>Gets the native engine label for this operating system.</summary>
    public string NativeLabel { get; }

    /// <summary>Gets whether LibVLC can be chosen.</summary>
    public bool LibVlcEnabled => _libVlcAvailable;

    /// <summary>Gets the reason LibVLC is disabled, or empty when it is available.</summary>
    public string LibVlcReason { get; }

    /// <summary>Gets whether the missing-LibVLC note is shown.</summary>
    public bool ShowLibVlcReason => LibVlcReason.Length > 0;

    /// <summary>Gets the engine document path.</summary>
    public string EngineDocumentPath => EngineDocument;

    /// <summary>Gets the languages the operator can pick.</summary>
    public IReadOnlyList<LanguageOption> Languages { get; }

    /// <summary>Gets or sets the language row. The stored value is <see cref="LanguageOption.Code"/>.</summary>
    public LanguageOption? SelectedLanguage
    {
        get => Languages.FirstOrDefault(option => string.Equals(option.Code, Language, StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault();
        set
        {
            if (value is null || string.Equals(value.Code, Language, StringComparison.OrdinalIgnoreCase))
                return;

            Language = value.Code;
        }
    }

    /// <summary>Gets the engine rows. Native is always enabled.</summary>
    public IReadOnlyList<EngineOption> Engines { get; }

    /// <summary>Gets or sets the selected language code.</summary>
    [ObservableProperty]
    private string _language = Translations.DefaultLanguage;

    /// <summary>Gets or sets whether logging is on. A change is stored.</summary>
    [ObservableProperty]
    private bool _logging;

    /// <summary>Gets or sets whether crossfade is on. A change is stored and applies on the next transition.</summary>
    [ObservableProperty]
    private bool _crossfade;

    /// <summary>
    /// Gets or sets whether engine video output is capped at 720p.
    /// A machine under 5 GB shows this checked and ignores a change.
    /// </summary>
    [ObservableProperty]
    private bool _capVideo720;

    /// <summary>Gets or sets whether the operator miniature is shown. A change is stored at once.</summary>
    [ObservableProperty]
    private bool _showMiniature = true;

    /// <summary>
    /// Gets or sets how far Next seeks into the new item when crossfade is on, in milliseconds.
    /// The slider runs from <see cref="PlaybackCrossfade.ForwardMinimumMs"/> to <see cref="PlaybackCrossfade.ForwardMaximumMs"/>.
    /// </summary>
    [ObservableProperty]
    private double _crossfadeForwardMs = PlaybackCrossfade.OpeningSkipMs;

    /// <summary>Gets or sets the engine row. A disabled row is ignored, and a change is stored.</summary>
    [ObservableProperty]
    private EngineOption? _selectedEngine;

    partial void OnLanguageChanged(string value)
    {
        if (Languages is not null)
            OnPropertyChanged(nameof(SelectedLanguage));
        PersistLanguage(value);
    }

    partial void OnLoggingChanged(bool value) => PersistFlag(SettingKeys.Logging, value, "false");

    partial void OnCrossfadeChanged(bool value) => PersistFlag(SettingKeys.Crossfade, value, "false");

    partial void OnShowMiniatureChanged(bool value) => PersistFlag(SettingKeys.ShowMiniature, value, "true");

    partial void OnCapVideo720Changed(bool value)
    {
        if (!CanChangeCapVideo720)
        {
            if (!value)
                CapVideo720 = true;
            return;
        }

        PersistFlag(SettingKeys.CapVideo720, value, "false");
    }

    partial void OnCrossfadeForwardMsChanged(double value)
    {
        var clamped = ClampForward(value);
        if (Math.Abs(clamped - value) > 0.0001)
        {
            CrossfadeForwardMs = clamped;
            return;
        }

        OnPropertyChanged(nameof(CrossfadeForwardText));
        PersistForward(clamped);
    }

    partial void OnSelectedEngineChanged(EngineOption? value)
    {
        if (value is { Enabled: false })
        {
            SelectedEngine = Engines[0];
            return;
        }

        if (_loading || value is null)
            return;

        PersistEngine(value.Value);
    }

    /// <summary>
    /// Writes language, logging, crossfade, the forward skip, and the engine. A fallback Native display does not erase a saved LibVLC choice.
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        PersistLanguage(Language);
        PersistFlag(SettingKeys.Logging, Logging, "false");
        PersistFlag(SettingKeys.Crossfade, Crossfade, "false");
        PersistFlag(SettingKeys.ShowMiniature, ShowMiniature, "true");
        if (CanChangeCapVideo720)
            PersistFlag(SettingKeys.CapVideo720, CapVideo720, "false");
        PersistForward(CrossfadeForwardMs);
        PersistEngine(SelectedEngine?.Value ?? EngineChoice.NativeSetting);
    }

    /// <summary>
    /// Restores the drafts from the store and writes nothing.
    /// </summary>
    [RelayCommand]
    private void Cancel() => Load();

    private void Load()
    {
        _loading = true;
        Language = _settings.GetSetting(SettingKeys.Language, Translations.DefaultLanguage);
        if (string.IsNullOrWhiteSpace(Language))
            Language = Translations.DefaultLanguage;

        Logging = string.Equals(_settings.GetSetting(SettingKeys.Logging, "false"), "true", StringComparison.OrdinalIgnoreCase);
        Crossfade = string.Equals(_settings.GetSetting(SettingKeys.Crossfade, "false"), "true", StringComparison.OrdinalIgnoreCase);
        ShowMiniature = !string.Equals(_settings.GetSetting(SettingKeys.ShowMiniature, "true"), "false", StringComparison.OrdinalIgnoreCase);
        CapVideo720 = !CanChangeCapVideo720
            || string.Equals(_settings.GetSetting(SettingKeys.CapVideo720, "false"), "true", StringComparison.OrdinalIgnoreCase);
        CrossfadeForwardMs = PlaybackCrossfade.ReadForwardMs(_settings);

        var saved = _settings.GetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting);
        var showNative = !_libVlcAvailable && string.Equals(saved, EngineChoice.LibVlcSetting, StringComparison.Ordinal);
        var value = showNative ? EngineChoice.NativeSetting : saved;
        SelectedEngine = Engines.FirstOrDefault(option => string.Equals(option.Value, value, StringComparison.Ordinal))
            ?? Engines[0];
        _loading = false;
        OnPropertyChanged(nameof(SelectedLanguage));
    }

    private void PersistLanguage(string code)
    {
        if (_loading || string.IsNullOrWhiteSpace(code))
            return;

        var saved = _settings.GetSetting(SettingKeys.Language, Translations.DefaultLanguage);
        if (string.IsNullOrWhiteSpace(saved))
            saved = Translations.DefaultLanguage;
        if (string.Equals(saved, code, StringComparison.OrdinalIgnoreCase))
            return;

        _settings.SetSetting(SettingKeys.Language, code);
        _translations?.SetLanguage(code);
    }

    private void PersistFlag(string key, bool value, string fallback)
    {
        if (_loading)
            return;

        var text = value ? "true" : "false";
        var saved = _settings.GetSetting(key, fallback);
        if (string.Equals(saved, text, StringComparison.OrdinalIgnoreCase))
            return;

        _settings.SetSetting(key, text);
    }

    private void PersistForward(double milliseconds)
    {
        if (_loading)
            return;

        var text = ((long)Math.Round(milliseconds)).ToString(CultureInfo.InvariantCulture);
        var fallback = PlaybackCrossfade.OpeningSkipMs.ToString(CultureInfo.InvariantCulture);
        var saved = _settings.GetSetting(SettingKeys.CrossfadeForward, fallback);
        if (string.Equals(saved, text, StringComparison.Ordinal))
            return;

        _settings.SetSetting(SettingKeys.CrossfadeForward, text);
    }

    private static double ClampForward(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return PlaybackCrossfade.OpeningSkipMs;

        var rounded = Math.Round(value);
        if (rounded < PlaybackCrossfade.ForwardMinimumMs)
            return PlaybackCrossfade.ForwardMinimumMs;
        if (rounded > PlaybackCrossfade.ForwardMaximumMs)
            return PlaybackCrossfade.ForwardMaximumMs;

        return rounded;
    }

    private void PersistEngine(string selected)
    {
        if (_loading)
            return;

        var saved = _settings.GetSetting(SettingKeys.MediaEngine, EngineChoice.NativeSetting);
        var showingFallback = !_libVlcAvailable
            && string.Equals(saved, EngineChoice.LibVlcSetting, StringComparison.Ordinal)
            && string.Equals(selected, EngineChoice.NativeSetting, StringComparison.Ordinal);
        if (showingFallback || (!_libVlcAvailable && string.Equals(selected, EngineChoice.LibVlcSetting, StringComparison.Ordinal)))
            return;
        if (string.Equals(saved, selected, StringComparison.Ordinal))
            return;

        _settings.SetSetting(SettingKeys.MediaEngine, selected);
    }

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(PlaybackTitle));
        OnPropertyChanged(nameof(PlaybackDescription));
        OnPropertyChanged(nameof(LanguageLabel));
        OnPropertyChanged(nameof(LoggingLabel));
        OnPropertyChanged(nameof(CrossfadeLabel));
        OnPropertyChanged(nameof(CapVideo720Label));
        OnPropertyChanged(nameof(ShowMiniatureLabel));
        OnPropertyChanged(nameof(CrossfadeForwardLabel));
        OnPropertyChanged(nameof(EngineLabel));
        OnPropertyChanged(nameof(SaveText));
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(ShortcutsTitle));
        OnPropertyChanged(nameof(ShortcutKeyHeader));
        OnPropertyChanged(nameof(ShortcutActionHeader));
        OnPropertyChanged(nameof(Shortcuts));
    }

    private string KeyText(OperatorShortcut shortcut)
    {
        var key = shortcut.Key switch
        {
            OperatorKey.Space => Text("Hotkey_Space", "Space"),
            OperatorKey.Escape => Text("Hotkey_Escape", "Esc"),
            OperatorKey.Up => Text("Hotkey_Up", "Up Arrow"),
            OperatorKey.Down => Text("Hotkey_Down", "Down Arrow"),
            OperatorKey.Left => Text("Hotkey_Left", "Left Arrow"),
            OperatorKey.Right => Text("Hotkey_Right", "Right Arrow"),
            OperatorKey.F => "F",
            OperatorKey.S => "S",
            OperatorKey.O => "O",
            _ => shortcut.Key.ToString()
        };

        if (shortcut.Modifiers == OperatorModifiers.Control)
            return Text("Hotkey_Control", "Ctrl") + " + " + key;

        return key;
    }

    private string ActionText(HotkeyMatch match)
    {
        var seconds = match.SeekMilliseconds / 1000;
        return match.Action switch
        {
            OperatorAction.PlayPause => Text("Hotkey_PlayPause", "Play / Pause"),
            OperatorAction.StopOrClearSearch => Text("Hotkey_StopOrClearSearch", "Stop playback / Clear search focus"),
            OperatorAction.FocusLibrarySearch => Text("Hotkey_FocusLibrarySearch", "Focus the Library Search box"),
            OperatorAction.SavePlaylist => Text("Hotkey_SavePlaylist", "Save the current playlist"),
            OperatorAction.OpenPlaylist => Text("Hotkey_OpenPlaylist", "Open a saved playlist"),
            OperatorAction.VolumeUp => Text("Hotkey_VolumeUp", "Increase Volume"),
            OperatorAction.VolumeDown => Text("Hotkey_VolumeDown", "Decrease Volume"),
            OperatorAction.SeekBack => string.Format(CultureInfo.InvariantCulture, Text("Hotkey_SeekBack", "Seek backward {0} seconds"), seconds),
            OperatorAction.SeekForward => string.Format(CultureInfo.InvariantCulture, Text("Hotkey_SeekForward", "Seek forward {0} seconds"), seconds),
            _ => match.Action.ToString()
        };
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private static string Reason(EnginePlatform platform) => platform switch
    {
        EnginePlatform.Windows => WindowsLibVlcReason,
        EnginePlatform.Flatpak => FlatpakLibVlcReason,
        _ => LinuxLibVlcReason
    };
}
