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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Adoracion.App.Services;
using Adoracion.Core.Displays;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Settings;

namespace Adoracion.UITests;

/// <summary>
/// The operator window and the audience window land on different screens when there are two.
/// </summary>
public class WindowArrangementTests
{
    /// <summary>
    /// The audience window is placed on the second screen and goes full screen. The operator fills the first work area.
    /// </summary>
    [AvaloniaFact]
    public void Two_screens_put_the_audience_full_screen_on_the_second()
    {
        var layout = new FakeLayout(Screen("primary", true, 0), Screen("projector", false, 1920));
        var operatorWindow = new Window();
        var audienceWindow = new Window { Width = 800, Height = 600 };
        operatorWindow.Show();
        audienceWindow.Show();

        var log = new ListLog();
        new WindowArrangement(operatorWindow, audienceWindow, layout, () => null, log, new MemorySettings()).Apply();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new PixelPoint(1920, 0), audienceWindow.Position);
        Assert.Equal(WindowState.FullScreen, audienceWindow.WindowState);
        Assert.Equal(new PixelPoint(0, 0), operatorWindow.Position);
        Assert.Equal(1920, operatorWindow.Width);
        Assert.Equal(1040, operatorWindow.Height);
        Assert.Contains(log.Lines, line => line.Contains("projector", StringComparison.Ordinal));

        audienceWindow.Close();
        operatorWindow.Close();
    }

    /// <summary>
    /// With one screen the audience window is not forced full screen over the operator.
    /// </summary>
    [AvaloniaFact]
    public void One_screen_leaves_the_audience_window_alone()
    {
        var layout = new FakeLayout(Screen("primary", true, 0));
        var operatorWindow = new Window();
        var audienceWindow = new Window();
        operatorWindow.Show();
        audienceWindow.Show();

        new WindowArrangement(operatorWindow, audienceWindow, layout, () => null, new ListLog(), new MemorySettings()).Apply();
        Dispatcher.UIThread.RunJobs();

        Assert.NotEqual(WindowState.FullScreen, audienceWindow.WindowState);
        audienceWindow.Close();
        operatorWindow.Close();
    }

    /// <summary>
    /// Plugging in a projector while the app runs moves the audience window to it.
    /// </summary>
    [AvaloniaFact]
    public void A_display_change_moves_the_audience_window()
    {
        var layout = new FakeLayout(Screen("primary", true, 0));
        var operatorWindow = new Window();
        var audienceWindow = new Window();
        operatorWindow.Show();
        audienceWindow.Show();
        new WindowArrangement(operatorWindow, audienceWindow, layout, () => null, new ListLog(), new MemorySettings()).Apply();

        layout.Items.Add(Screen("projector", false, 1920));
        layout.Raise();
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new PixelPoint(1920, 0), audienceWindow.Position);
        Assert.Equal(WindowState.FullScreen, audienceWindow.WindowState);
        audienceWindow.Close();
        operatorWindow.Close();
    }

    /// <summary>
    /// Choosing another audience screen moves that window there and puts the operator on the other screen.
    /// </summary>
    [AvaloniaFact]
    public void Changing_the_saved_screen_moves_the_audience_window()
    {
        var layout = new FakeLayout(Screen("primary", true, 0), Screen("projector", false, 1920));
        var store = new MemorySettings();
        store.SetSetting(SettingKeys.SelectedScreen, "projector");
        var operatorWindow = new Window();
        var audienceWindow = new Window { Width = 800, Height = 600 };
        operatorWindow.Show();
        audienceWindow.Show();

        new WindowArrangement(
            operatorWindow,
            audienceWindow,
            layout,
            () => store.GetSetting(SettingKeys.SelectedScreen),
            new ListLog(),
            store).Apply();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new PixelPoint(1920, 0), audienceWindow.Position);
        Assert.Equal(new PixelPoint(0, 0), operatorWindow.Position);

        store.SetSetting(SettingKeys.SelectedScreen, "primary");
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new PixelPoint(0, 0), audienceWindow.Position);
        Assert.Equal(WindowState.FullScreen, audienceWindow.WindowState);
        Assert.Equal(new PixelPoint(1920, 0), operatorWindow.Position);
        audienceWindow.Close();
        operatorWindow.Close();
    }

    private static DisplayScreen Screen(string id, bool primary, int x) =>
        new(id, x, 0, 1920, 1080, x, 0, 1920, 1040, primary, 1);

    private sealed class FakeLayout : IDisplayLayout
    {
        public FakeLayout(params DisplayScreen[] screens) => Items = screens.ToList();

        public List<DisplayScreen> Items { get; }

        public IReadOnlyList<DisplayScreen> Screens => Items;

        public event EventHandler? Changed;

        public void RequestScreenDetails()
        {
        }

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class ListLog : ILoggingService
    {
        public List<string> Lines { get; } = new();

        public void Log(string message) => Lines.Add(message);
    }
}

/// <summary>
/// Stores settings in memory and raises <see cref="ISettingsStore.SettingChanged"/>.
/// </summary>
internal sealed class MemorySettings : ISettingsStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public event EventHandler<SettingChangedEventArgs>? SettingChanged;

    public string GetSetting(string key, string defaultValue = "") =>
        _values.TryGetValue(key, out var value) ? value : defaultValue;

    public void SetSetting(string key, string value)
    {
        if (string.IsNullOrEmpty(key))
            return;

        if (_values.TryGetValue(key, out var existing) && existing == value)
            return;

        _values[key] = value;
        SettingChanged?.Invoke(this, new SettingChangedEventArgs(key));
    }
}
