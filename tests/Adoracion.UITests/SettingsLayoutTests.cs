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
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.Converters;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;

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
                     "FolderIcon", "LanguageIcon", "MonitorIcon", "ContrastIcon",
                     "PaletteIcon", "UpdateIcon", "InfoIcon"
                 })
        {
            Assert.IsAssignableFrom<Geometry>(converter.Convert(key, typeof(Geometry), null, CultureInfo.InvariantCulture));
        }

        Assert.Null(converter.Convert("NotAnIcon", typeof(Geometry), null, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The sidebar lists seven pages. The third page is the screen page.
    /// </summary>
    [AvaloniaFact]
    public void Sidebar_lists_seven_pages_and_the_third_is_screen()
    {
        var window = new SettingsWindow { DataContext = new SettingsViewModel() };
        window.Show();

        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        Assert.Equal(7, sidebar.Items.Count);

        sidebar.SelectedIndex = 2;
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
}
