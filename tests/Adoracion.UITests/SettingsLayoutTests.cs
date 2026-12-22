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
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.LogicalTree;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Generic;
using Adoracion.App.Controls;
using Adoracion.App.Converters;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Displays;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Settings;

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
                     "FolderIcon", "LanguageIcon", "PlayArrowIcon", "RemoteIcon", "MonitorIcon", "ContrastIcon",
                     "PaletteIcon", "ImageIcon", "UpdateIcon", "InfoIcon"
                 })
        {
            Assert.IsAssignableFrom<Geometry>(converter.Convert(key, typeof(Geometry), null, CultureInfo.InvariantCulture));
        }

        Assert.Null(converter.Convert("NotAnIcon", typeof(Geometry), null, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The sidebar lists ten pages. The fifth page is the screen page.
    /// </summary>
    [AvaloniaFact]
    public void Sidebar_lists_ten_pages_and_the_fifth_is_screen()
    {
        var window = new SettingsWindow { DataContext = new SettingsViewModel() };
        window.Show();

        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        Assert.Equal(10, sidebar.Items.Count);

        sidebar.SelectedIndex = 4;
        var content = window.GetVisualDescendants().Single(control => control.Name == "PART_Content");
        var text = string.Join(" ", content.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("Screen Selection", text);
        window.Close();
    }

    /// <summary>
    /// The settings window uses the v1 page color, and the selected page is primary text with no fill.
    /// </summary>
    [AvaloniaFact]
    public void Settings_page_is_darker_than_the_sidebar_and_selection_is_primary_text()
    {
        var window = new SettingsWindow { DataContext = new SettingsViewModel() };
        window.Show();

        Assert.Equal(Color.Parse("#111521"), ((ISolidColorBrush)window.Background!).Color);
        var content = window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_Content");
        Assert.Equal(Color.Parse("#111521"), ((ISolidColorBrush)content.Background!).Color);

        var sidebar = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "PART_Sidebar");
        var rail = sidebar.GetVisualAncestors().OfType<Border>().First();
        Assert.Equal(Color.Parse("#1a1f2e"), ((ISolidColorBrush)rail.Background!).Color);

        var selected = sidebar.GetVisualDescendants().OfType<ListBoxItem>().Single(item => item.IsSelected);
        var presenter = selected.GetVisualDescendants().OfType<ContentPresenter>().Single(part => part.Name == "PART_ContentPresenter");
        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)presenter.Background!).Color);
        Assert.Equal(Color.Parse("#1e4ddc"), ((ISolidColorBrush)presenter.Foreground!).Color);
        Assert.Equal(FontWeight.SemiBold, presenter.FontWeight);
        Assert.Equal(Color.Parse("#1e4ddc"), ((ISolidColorBrush)selected.GetVisualDescendants().OfType<PathIcon>().Single().Foreground!).Color);

        var idle = sidebar.GetVisualDescendants().OfType<ListBoxItem>().First(item => !item.IsSelected);
        var idlePresenter = idle.GetVisualDescendants().OfType<ContentPresenter>().Single(part => part.Name == "PART_ContentPresenter");
        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)idlePresenter.Background!).Color);
        Assert.Equal(Color.Parse("#64748b"), ((ISolidColorBrush)idlePresenter.Foreground!).Color);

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

        sidebar.SelectedIndex = 6;
        window.UpdateLayout();
        var scroll = shell.GetVisualDescendants().OfType<ScrollViewer>()
            .Where(viewer => !viewer.GetVisualAncestors().Contains(sidebar))
            .OrderByDescending(viewer => viewer.Extent.Height)
            .First();
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height + 1);

        Wheel(scroll, window, deltaY: 1);
        Assert.Equal(5, sidebar.SelectedIndex);

        sidebar.SelectedIndex = 6;
        window.UpdateLayout();
        Wheel(scroll, window, deltaY: -1);
        Assert.Equal(6, sidebar.SelectedIndex);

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
                folders: new FoldersSettingsViewModel(store, "/tmp/hymns"),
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
    /// Choosing a language, a screen, or logging stores that choice without a separate save button.
    /// </summary>
    [AvaloniaFact]
    public void Settings_dropdowns_store_the_selection()
    {
        var store = new MemorySettings();
        var catalog = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string> { ["__displayName"] = "English" },
            ["es"] = new Dictionary<string, string> { ["__displayName"] = "Español" }
        };
        var translations = new Translations(store, catalog);
        var general = new GeneralSettingsViewModel(store, translations, true, EnginePlatform.Linux);
        var screen = new ScreenSettingsViewModel(store, new TwoScreens());
        var settings = new SettingsViewModel(
            translations,
            general,
            text: new TextWallpaperViewModel(store),
            screen: screen);
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 640 };
        window.Show();

        settings.SelectedPage = settings.Pages.Single(page => page.Id == "language");
        window.UpdateLayout();
        var language = Content(window).GetVisualDescendants().OfType<ComboBox>().Single();
        Assert.Equal("English", ((LanguageOption)language.SelectedItem!).Label);
        language.SelectedIndex = 1;
        Assert.Equal("es", store.GetSetting(SettingKeys.Language));

        settings.SelectedPage = settings.Pages.Single(page => page.Id == "playback");
        window.UpdateLayout();
        var logging = Content(window).GetVisualDescendants().OfType<ToggleSwitch>().First();
        logging.IsChecked = true;
        Assert.Equal("true", store.GetSetting(SettingKeys.Logging, "false"));
        var cap = Content(window).GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(toggle => Equals(toggle.Content, "Caps engine video output at 720p"));
        if (cap.IsEnabled)
        {
            cap.IsChecked = true;
            Assert.Equal("true", store.GetSetting(SettingKeys.CapVideo720, "false"));
        }
        else
        {
            Assert.True(cap.IsChecked);
        }
        var engine = Content(window).GetVisualDescendants().OfType<ComboBox>().Single();
        engine.SelectedIndex = 1;
        Assert.Equal(EngineChoice.LibVlcSetting, store.GetSetting(SettingKeys.MediaEngine));
        var forward = Content(window).GetVisualDescendants().OfType<Slider>().Single(slider => slider.Name == "CrossfadeForwardSlider");
        Assert.Equal(Crossfade.ForwardMinimumMs, forward.Minimum);
        Assert.Equal(Crossfade.ForwardMaximumMs, forward.Maximum);
        Assert.Equal(Crossfade.OpeningSkipMs, forward.Value);
        Assert.Contains(
            Content(window).GetVisualDescendants().OfType<TextBlock>(),
            block => block.Text == "Crossfade forward on next (ms)");
        forward.Value = 4500;
        Assert.Equal("4500", store.GetSetting(SettingKeys.CrossfadeForward, ""));

        settings.SelectedPage = settings.Pages.Single(page => page.Id == "screen");
        window.UpdateLayout();
        var screens = Content(window).GetVisualDescendants().OfType<ComboBox>().Single();
        Assert.Equal("projector (Secondary)", ((ScreenOption)screens.SelectedItem!).Label);
        screens.SelectedIndex = 0;
        Assert.Equal("primary", store.GetSetting(SettingKeys.SelectedScreen));

        settings.SelectedPage = settings.Pages.Single(page => page.Id == "text");
        window.UpdateLayout();
        var positions = Content(window).GetVisualDescendants().OfType<Button>().Count(button => button.Classes.Contains("pos"));
        Assert.Equal(9, positions);

        window.Close();
    }

    /// <summary>
    /// A click on the LibVLC row selects it when detection found the library.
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
    /// The playback page lists the operator shortcuts under the engine card.
    /// </summary>
    [AvaloniaFact]
    public void Playback_page_shows_the_shortcut_list()
    {
        var settings = new SettingsViewModel(general: new GeneralSettingsViewModel(new MemorySettings(), null, true, EnginePlatform.Linux));
        settings.SelectedPage = settings.Pages.Single(page => page.Id == "playback");
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var labels = Content(window).GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.Contains("Keyboard Shortcuts (Hotkeys)", labels);
        Assert.Contains("Key", labels);
        Assert.Contains("Action", labels);
        Assert.Contains("Space", labels);
        Assert.Contains("Play / Pause", labels);
        Assert.Contains("Ctrl + S", labels);
        Assert.Contains("Save the current playlist", labels);
        Assert.Contains("Right Arrow", labels);
        Assert.Contains("Seek forward 5 seconds", labels);
        Assert.Contains(
            Content(window).GetVisualDescendants().OfType<ToggleSwitch>(),
            toggle => Equals(toggle.Content, "Caps engine video output at 720p"));
        Assert.Equal(9, Content(window).GetVisualDescendants().OfType<Border>().Count(border => border.Classes.Contains("keycap")));

        window.Close();
    }

    /// <summary>
    /// Wallpaper is its own page. The image icon marks that section, and the text page keeps the overlay.
    /// </summary>
    [AvaloniaFact]
    public void Wallpaper_page_shows_the_image_icon_and_the_background()
    {
        var settings = new SettingsViewModel(text: new TextWallpaperViewModel(new MemorySettings()));
        settings.SelectedPage = settings.Pages.Single(page => page.Id == "wallpaper");
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 640 };
        window.Show();

        var content = Content(window);
        var labels = string.Join(" ", content.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("Wallpaper", labels);
        Assert.Contains("Background Image", labels);
        Assert.Contains(
            "Browse Image",
            content.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string));
        var icon = Assert.Single(content.GetVisualDescendants().OfType<PathIcon>());
        Assert.Equal(window.FindResource("ImageIcon"), icon.Data);

        settings.SelectedPage = settings.Pages.Single(page => page.Id == "text");
        window.UpdateLayout();
        var textPage = string.Join(" ", Content(window).GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("Overlay Welcome Text", textPage);
        Assert.DoesNotContain("Background Image", textPage);

        window.Close();
    }

    /// <summary>
    /// Save sits beside the overlay sentence, and each position cell fills the monitor so it can be chosen.
    /// </summary>
    [AvaloniaFact]
    public void Save_sits_beside_the_sentence_and_position_cells_fill_the_monitor()
    {
        var page = new TextWallpaperViewModel(new MemorySettings());
        var settings = new SettingsViewModel(text: page);
        settings.SelectedPage = settings.Pages.Single(item => item.Id == "text");
        var window = new SettingsWindow { DataContext = settings, Width = 1000, Height = 720 };
        window.Show();

        var content = Content(window);
        var box = content.GetVisualDescendants().OfType<TextBox>().First();
        var save = content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Save");
        var boxOrigin = box.TranslatePoint(new Point(0, 0), window)!.Value;
        var saveOrigin = save.TranslatePoint(new Point(0, 0), window)!.Value;
        Assert.True(saveOrigin.X >= boxOrigin.X + box.Bounds.Width - 4);
        Assert.True(box.Bounds.Height < 80);
        var boxMiddle = boxOrigin.Y + (box.Bounds.Height / 2);
        var saveMiddle = saveOrigin.Y + (save.Bounds.Height / 2);
        var delta = boxMiddle - saveMiddle;
        if (delta < 0)
            delta = -delta;
        Assert.True(delta < 12);

        var cells = content.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("pos")).ToList();
        Assert.Equal(9, cells.Count);
        Assert.Contains("selected", cells[6].Classes);
        foreach (var cell in cells)
        {
            Assert.True(cell.Bounds.Width > 30);
            Assert.True(cell.Bounds.Height > 16);
        }

        cells[1].Command!.Execute(cells[1].CommandParameter);
        window.UpdateLayout();
        Assert.Equal("TopCenter", page.Position);
        Assert.Contains("selected", cells[1].Classes);
        Assert.DoesNotContain("selected", cells[6].Classes);
        window.Close();
    }

    /// <summary>
    /// The text page places size beside opacity, and blur, depth, and opacity on one row.
    /// Opening the color field shows the saturation square.
    /// </summary>
    [AvaloniaFact]
    public void Text_page_pairs_sliders_and_opens_the_color_picker()
    {
        var page = new TextWallpaperViewModel(new MemorySettings());
        page.FontSize = 118;
        page.TextAlpha = 100;
        page.TextColor = "#00FFFF";
        page.Shadow = true;
        page.ShadowBlur = 41;
        page.ShadowDepth = 0;
        page.ShadowOpacity = 96;
        var settings = new SettingsViewModel(text: page);
        settings.SelectedPage = settings.Pages.Single(item => item.Id == "text");
        var window = new SettingsWindow { DataContext = settings, Width = 1100, Height = 900 };
        window.Show();
        window.UpdateLayout();

        var content = Content(window);
        var labels = content.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.Contains("118", labels);
        Assert.Contains("100%", labels);
        Assert.Contains("41", labels);
        Assert.Contains("96%", labels);
        Assert.Contains("Add depth and legibility behind overlay text.", labels);
        Assert.Contains("Add an outline stroke around the overlay text.", labels);

        var font = content.GetVisualDescendants().OfType<Slider>().First(slider => slider.Maximum == 400);
        var opacity = content.GetVisualDescendants().OfType<Slider>().First(slider => slider.Maximum == 100 && slider.Minimum == 0 && Math.Abs(slider.Value - 100) < 0.1);
        var fontOrigin = font.TranslatePoint(new Point(0, 0), window)!.Value;
        var opacityOrigin = opacity.TranslatePoint(new Point(0, 0), window)!.Value;
        Assert.True(opacityOrigin.X > fontOrigin.X + font.Bounds.Width - 8);
        Assert.True(Math.Abs(opacityOrigin.Y - fontOrigin.Y) < 8);

        var blur = content.GetVisualDescendants().OfType<Slider>().First(slider => slider.Maximum == 50);
        var depth = content.GetVisualDescendants().OfType<Slider>().First(slider => slider.Maximum == 20);
        var shadowOpacity = content.GetVisualDescendants().OfType<Slider>().First(slider => slider.Maximum == 100 && Math.Abs(slider.Value - 96) < 0.1);
        var blurOrigin = blur.TranslatePoint(new Point(0, 0), window)!.Value;
        var depthOrigin = depth.TranslatePoint(new Point(0, 0), window)!.Value;
        var shadowOrigin = shadowOpacity.TranslatePoint(new Point(0, 0), window)!.Value;
        Assert.True(depthOrigin.X > blurOrigin.X + 40);
        Assert.True(shadowOrigin.X > depthOrigin.X + 40);
        Assert.True(Math.Abs(depthOrigin.Y - blurOrigin.Y) < 8);
        Assert.True(Math.Abs(shadowOrigin.Y - blurOrigin.Y) < 8);

        var swatch = content.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("swatch"));
        var picker = Assert.Single(content.GetVisualDescendants().OfType<ColorPicker>(), item => item.Name == "TextColorPicker");
        var swatchOrigin = swatch.TranslatePoint(new Point(0, 0), window)!.Value;
        var pickerOrigin = picker.TranslatePoint(new Point(0, 0), window)!.Value;
        Assert.True(pickerOrigin.X > swatchOrigin.X + swatch.Bounds.Width);
        Assert.Equal("#00FFFF", picker.Color);
        var field = picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_Field");
        field.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        Assert.True(picker.IsDropDownOpen);
        var popup = Assert.Single(window.GetVisualDescendants().OfType<Popup>(), item => item.Name == "PART_Popup" && item.IsOpen);
        Assert.Contains(window.GetVisualDescendants().OfType<Control>(), control => control.Name == "PART_Sv");
        Assert.NotNull(popup);

        page.ChooseTextColorCommand.Execute("#FF0000");
        window.UpdateLayout();
        Assert.Equal("#FF0000", picker.Color);

        var borderLabel = content.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "Enable text border");
        var pageScroll = window.GetVisualDescendants().OfType<ScrollViewer>().First(viewer => viewer.Extent.Height > viewer.Viewport.Height + 1);
        var card = borderLabel.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("card"));
        pageScroll.Offset = new Vector(0, pageScroll.Extent.Height);
        window.UpdateLayout();
        var cardTop = card.TranslatePoint(new Point(0, 0), pageScroll)!.Value;
        var cardBottom = card.TranslatePoint(new Point(0, card.Bounds.Height), pageScroll)!.Value;
        Assert.True(cardTop.Y >= 0);
        Assert.True(cardBottom.Y <= pageScroll.Viewport.Height + 1);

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

    private static Visual Content(Window window) =>
        window.GetVisualDescendants().Single(control => control.Name == "PART_Content");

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

    private sealed class TwoScreens : IDisplayLayout
    {
        public IReadOnlyList<DisplayScreen> Screens { get; } =
        [
            new DisplayScreen("primary", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1),
            new DisplayScreen("projector", 1920, 0, 1920, 1080, 1920, 0, 1920, 1040, false, 1)
        ];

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
