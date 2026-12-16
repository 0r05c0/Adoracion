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

using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Converters;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Displays;
using Adoracion.Core.Media;

namespace Adoracion.UITests;

/// <summary>
/// Settings icons, the sidebar, and the single settings window.
/// </summary>
public class SettingsLayoutTests
{
    /// <summary>
    /// Every settings page icon, including the original contrast icon, is a geometry.
    /// </summary>
    [AvaloniaFact]
    public void Page_icons_resolve_to_geometry()
    {
        var converter = new IconKeyConverter();
        foreach (var key in new[]
                 {
                     "FolderIcon", "LanguageIcon", "PlayArrowIcon", "MonitorIcon", "ContrastIcon",
                     "PaletteIcon", "UpdateIcon", "InfoIcon"
                 })
        {
            Assert.IsAssignableFrom<Geometry>(converter.Convert(key, typeof(Geometry), null, CultureInfo.InvariantCulture));
        }

        Assert.Null(converter.Convert("NotAnIcon", typeof(Geometry), null, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The sidebar lists eight pages. The fourth page is the screen page.
    /// </summary>
    [AvaloniaFact]
    public void Sidebar_lists_eight_pages_and_the_fourth_is_screen()
    {
        var window = new SettingsWindow { DataContext = new SettingsViewModel() };
        window.Show();

        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        Assert.Equal(8, sidebar.Items.Count);

        sidebar.SelectedIndex = 3;
        var content = window.GetVisualDescendants().Single(control => control.Name == "PART_Content");
        var text = string.Join(" ", content.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("Screen Selection", text);
        window.Close();
    }

    /// <summary>
    /// The about page shows the WPF card: name, version, description, and the four resource links.
    /// </summary>
    [AvaloniaFact]
    public void About_page_shows_the_card_and_resource_links()
    {
        var about = new AboutSettingsViewModel(version: "9.9.9");
        var settings = new SettingsViewModel(about: about);
        settings.SelectedPage = settings.Pages.Single(page => page.Id == "about");
        var window = new SettingsWindow { DataContext = settings };
        window.Show();

        var content = window.GetVisualDescendants().Single(control => control.Name == "PART_Content");
        var text = string.Join(" ", content.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("About", text);
        Assert.Contains("Version 9.9.9", text);
        Assert.Contains("open source", text);
        Assert.Contains("Resources", text);

        var links = content.GetVisualDescendants().OfType<HyperlinkButton>().ToArray();
        Assert.Equal(
            new[]
            {
                AboutSettingsViewModel.WebsiteAddress,
                AboutSettingsViewModel.ReleaseNotesAddress,
                AboutSettingsViewModel.SupportAddress,
                AboutSettingsViewModel.LicenseAddress
            },
            links.Select(link => link.NavigateUri!.AbsoluteUri).ToArray());

        window.Close();
    }

    /// <summary>
    /// The settings button opens one window. A second click focuses that window.
    /// </summary>
    [AvaloniaFact]
    public void Settings_button_opens_one_window()
    {
        var window = new MainWindow();
        window.Show();

        var button = window.GetVisualDescendants().OfType<Button>().Single(candidate => candidate.Name == "PART_Settings");
        button.Command!.Execute(null);
        var opened = Assert.Single(window.OwnedWindows.OfType<SettingsWindow>());
        var activations = opened.ActivationRequests;

        button.Command.Execute(null);
        Assert.Same(opened, Assert.Single(window.OwnedWindows.OfType<SettingsWindow>()));
        Assert.True(opened.ActivationRequests > activations);

        opened.Close();
        window.Close();
    }

    /// <summary>
    /// The mouse wheel moves between settings pages and stops at the ends.
    /// A page that can still scroll keeps the wheel.
    /// </summary>
    [AvaloniaFact]
    public void Mouse_wheel_changes_the_settings_page()
    {
        var window = new SettingsWindow
        {
            DataContext = new SettingsViewModel(text: new TextWallpaperViewModel(new MemorySettings())),
            Width = 1000,
            Height = 640
        };
        window.Show();

        var shell = window.GetVisualDescendants().OfType<SettingsShell>().Single();
        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        Assert.Equal(0, sidebar.SelectedIndex);

        Wheel(sidebar, window, deltaY: -1);
        Assert.Equal(1, sidebar.SelectedIndex);

        Wheel(sidebar, window, deltaY: 1);
        Assert.Equal(0, sidebar.SelectedIndex);

        Wheel(sidebar, window, deltaY: 1);
        Assert.Equal(0, sidebar.SelectedIndex);

        sidebar.SelectedIndex = 5;
        window.UpdateLayout();
        var scroll = shell.GetVisualDescendants().OfType<ScrollViewer>()
            .Where(viewer => !viewer.GetVisualAncestors().Contains(sidebar))
            .OrderByDescending(viewer => viewer.Extent.Height)
            .First();
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height + 1);

        Wheel(scroll, window, deltaY: 1);
        Assert.Equal(4, sidebar.SelectedIndex);

        sidebar.SelectedIndex = 5;
        window.UpdateLayout();
        Wheel(scroll, window, deltaY: -1);
        Assert.Equal(5, sidebar.SelectedIndex);

        window.Close();
    }

    /// <summary>
    /// Every settings page parses and shows.
    /// </summary>
    [AvaloniaFact]
    public void Settings_pages_show()
    {
        var store = new MemorySettings();
        var window = new SettingsWindow
        {
            DataContext = new SettingsViewModel(
                general: new GeneralSettingsViewModel(store, null, false, EnginePlatform.Linux),
                folders: new FoldersSettingsViewModel(store, new IdleDialog(), "/tmp/hymns"),
                text: new TextWallpaperViewModel(store),
                screen: new ScreenSettingsViewModel(store, new OneScreen())),
            Width = 1000,
            Height = 640
        };
        window.Show();
        window.UpdateLayout();
        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        for (var i = 0; i < sidebar.ItemCount; i++)
        {
            sidebar.SelectedIndex = i;
            window.UpdateLayout();
            Assert.Equal(i, sidebar.SelectedIndex);
        }

        window.Close();
    }

    /// <summary>
    /// A click on the LibVLC row selects it when detection found the library, and does nothing when it did not.
    /// </summary>
    [AvaloniaFact]
    public void LibVlc_row_can_be_selected_when_the_library_is_present()
    {
        var store = new MemorySettings();
        var page = new GeneralSettingsViewModel(store, null, true, EnginePlatform.Linux);
        var settings = new SettingsViewModel(general: page);
        settings.SelectedPage = settings.Pages.Single(candidate => candidate.Id == "playback");
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 640 };
        window.Show();
        window.UpdateLayout();

        var combo = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "EngineList");
        combo.IsDropDownOpen = true;
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        var items = combo.GetVisualDescendants().OfType<ComboBoxItem>().ToList();
        if (items.Count < 2)
            items = window.GetVisualDescendants().OfType<ComboBoxItem>().ToList();

        Assert.Equal(2, items.Count);
        var libVlc = items[1];
        Assert.True(libVlc.IsEnabled);
        Assert.Equal(EngineChoice.LibVlcSetting, ((EngineOption)libVlc.DataContext!).Value);

        var at = libVlc.TranslatePoint(new Point(libVlc.Bounds.Width / 2, libVlc.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(EngineChoice.LibVlcSetting, page.SelectedEngine!.Value);
        Assert.Equal(EngineChoice.LibVlcSetting, ((EngineOption)combo.SelectedItem!).Value);
        window.Close();
    }

    /// <summary>
    /// A missing LibVLC leaves that row disabled, and a click keeps Native selected.
    /// </summary>
    [AvaloniaFact]
    public void Missing_libvlc_row_stays_unselected()
    {
        var page = new GeneralSettingsViewModel(new MemorySettings(), null, false, EnginePlatform.Linux);
        var settings = new SettingsViewModel(general: page);
        settings.SelectedPage = settings.Pages.Single(candidate => candidate.Id == "playback");
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 640 };
        window.Show();
        window.UpdateLayout();

        var combo = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "EngineList");
        combo.IsDropDownOpen = true;
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        var libVlc = window.GetVisualDescendants().OfType<ComboBoxItem>().Single(item => item.DataContext is EngineOption option && option.Value == EngineChoice.LibVlcSetting);
        Assert.False(libVlc.IsEnabled);

        var at = libVlc.TranslatePoint(new Point(libVlc.Bounds.Width / 2, libVlc.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(EngineChoice.NativeSetting, page.SelectedEngine!.Value);
        window.Close();
    }

    /// <summary>
    /// A theme mode card uses the large v1 size.
    /// </summary>
    [AvaloniaFact]
    public void Theme_mode_card_uses_the_large_size()
    {
        var button = new Button { Classes = { "mode" } };
        var window = new Window { Content = button, Width = 400, Height = 240 };
        window.Show();

        Assert.Equal(200, button.Width);
        Assert.Equal(128, button.Height);
        window.Close();
    }

    private static void Wheel(Control origin, Window window, double deltaY)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        origin.RaiseEvent(new PointerWheelEventArgs(
            origin,
            pointer,
            window,
            new Point(12, 12),
            1,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other),
            KeyModifiers.None,
            new Vector(0, deltaY)));
    }

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Dismiss);
    }

    private sealed class OneScreen : IDisplayLayout
    {
        public IReadOnlyList<DisplayScreen> Screens { get; } =
            [new DisplayScreen("primary", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1)];

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public void RequestScreenDetails()
        {
        }
    }
}
