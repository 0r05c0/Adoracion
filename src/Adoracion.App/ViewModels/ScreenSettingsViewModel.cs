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
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Adoracion.Core.Displays;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One screen in the audience dropdown.
/// </summary>
public sealed class ScreenOption : INotifyPropertyChanged
{
    private string _label;

    /// <summary>
    /// Creates a row for <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The screen id that is stored.</param>
    /// <param name="label">The name shown in the dropdown.</param>
    public ScreenOption(string id, string label)
    {
        Id = id;
        _label = label;
    }

    /// <summary>Gets the screen id.</summary>
    public string Id { get; }

    /// <summary>Gets the dropdown text.</summary>
    public string Label => _label;

    /// <summary>
    /// Occurs when <see cref="Label"/> changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Replaces the dropdown text after the language changes.
    /// </summary>
    /// <param name="label">The name in the active language.</param>
    internal void SetLabel(string label)
    {
        if (_label == label)
            return;

        _label = label;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
    }
}

/// <summary>
/// Picks the audience screen. One screen leaves the dropdown disabled.
/// </summary>
public partial class ScreenSettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Gets the English notice shown when only one screen is connected.</summary>
    public const string SingleScreenMessage = "A secondary monitor is not available";

    private readonly ISettingsStore _settings;
    private readonly Translations? _translations;
    private readonly IReadOnlyList<DisplayScreen> _displays;
    private readonly bool _canChoose;
    private readonly LanguageWatch _languageWatch;
    private bool _loading = true;

    /// <summary>
    /// Creates the page from the current displays.
    /// </summary>
    /// <param name="settings">Stores <see cref="SettingKeys.SelectedScreen"/>.</param>
    /// <param name="layout">The display port.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    public ScreenSettingsViewModel(ISettingsStore settings, IDisplayLayout layout, Translations? translations = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ArgumentNullException.ThrowIfNull(layout);
        _translations = translations;
        layout.RequestScreenDetails();
        var primary = Text("Label_Primary", "Primary");
        var secondary = Text("Label_Secondary", "Secondary");

        _displays = layout.Screens.ToArray();
        _canChoose = _displays.Count > 1;
        Screens = _displays.Select(screen => new ScreenOption(screen.Id, LabelFor(screen, primary, secondary))).ToArray();
        var saved = _settings.GetSetting(SettingKeys.SelectedScreen, string.Empty);
        var choice = DisplayPlacement.Select(_displays, string.IsNullOrEmpty(saved) ? null : saved);
        Selected = Screens.FirstOrDefault(option => option.Id == choice.AudienceId);
        _loading = false;
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Text("Section_ScreenSelection_Title", "Screen Selection");

    /// <summary>Gets the page description.</summary>
    public string Description => Text("Section_ScreenSelection_Description", "Choose which display to use for media playback.");

    /// <summary>Gets whether the operator can pick a screen. One screen disables the dropdown.</summary>
    public bool CanChoose => _canChoose;

    /// <summary>Gets the notice shown when the dropdown is disabled. Empty when a choice exists.</summary>
    public string SingleScreenTip => _canChoose ? string.Empty : Text("Tooltip_NoSecondaryMonitor", SingleScreenMessage);

    /// <summary>Gets the screens in layout order.</summary>
    public IReadOnlyList<ScreenOption> Screens { get; }

    /// <summary>Gets or sets the audience screen. A change is stored when more than one screen exists.</summary>
    [ObservableProperty]
    private ScreenOption? _selected;

    partial void OnSelectedChanged(ScreenOption? value)
    {
        if (_loading || value is null || !_canChoose)
            return;

        _settings.SetSetting(SettingKeys.SelectedScreen, value.Id);
    }

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        var primary = Text("Label_Primary", "Primary");
        var secondary = Text("Label_Secondary", "Secondary");
        for (var index = 0; index < _displays.Count; index++)
            Screens[index].SetLabel(LabelFor(_displays[index], primary, secondary));

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(SingleScreenTip));
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private static string LabelFor(DisplayScreen screen, string primary, string secondary)
    {
        var name = screen.Id.Replace(@"\\.\", string.Empty, StringComparison.Ordinal);
        return name + " (" + (screen.IsPrimary ? primary : secondary) + ")";
    }
}
