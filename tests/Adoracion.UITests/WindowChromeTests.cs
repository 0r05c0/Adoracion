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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Displays;
using Adoracion.Core.Settings;

namespace Adoracion.UITests;

/// <summary>
/// The window frame, the title bar, the display picker, the playlist header, and the search box states.
/// </summary>
public class WindowChromeTests
{
    private static Color Resource(string key)
    {
        Assert.True(Application.Current!.TryGetResource(key, null, out var brush));
        return ((ISolidColorBrush)brush!).Color;
    }

    private static T Named<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(candidate => candidate.Name == name);

    /// <summary>
    /// A window that fills the work area has no frame. A smaller window gets a rounded blue border.
    /// </summary>
    [AvaloniaFact]
    public void Frame_is_blue_and_round_only_when_the_window_is_not_filled()
    {
        var window = new MainWindow();
        window.Show();
        var frame = window.FindControl<Border>("WindowFrame")!;
        var layout = new AvaloniaDisplayLayout(window.Screens);
        var work = DisplayPlacement.Maximize(layout.Screens[0]);

        WindowPlacement.MoveTo(window, work);
        Assert.True(WindowPlacement.Fills(window, work));
        Assert.DoesNotContain("windowed", frame.Classes);
        Assert.Equal(new CornerRadius(0), frame.CornerRadius);

        var maximize = Named<Button>(window, "PART_Maximize");
        maximize.Command!.Execute(null);
        Assert.Contains("windowed", frame.Classes);
        Assert.Equal(new CornerRadius(12), frame.CornerRadius);
        Assert.Equal(Resource("Primary"), ((ISolidColorBrush)frame.BorderBrush!).Color);
        Assert.False(WindowPlacement.Fills(window, work));

        maximize.Command!.Execute(null);
        Assert.DoesNotContain("windowed", frame.Classes);
        Assert.True(WindowPlacement.Fills(window, work));
        window.Close();
    }

    /// <summary>
    /// Restoring puts a 1100 by 720 window in the middle of the work area, not at its corner.
    /// </summary>
    [AvaloniaFact]
    public void Restoring_centers_the_window_in_the_work_area()
    {
        var window = new MainWindow();
        window.Show();
        var layout = new AvaloniaDisplayLayout(window.Screens);
        var work = DisplayPlacement.Maximize(layout.Screens[0]);
        WindowPlacement.MoveTo(window, work);

        Named<Button>(window, "PART_Maximize").Command!.Execute(null);

        var scaling = layout.Screens[0].Scale;
        var expected = DisplayPlacement.Centered(work, (int)(1100 * scaling), (int)(720 * scaling));
        Assert.Equal(new PixelPoint(expected.X, expected.Y), window.Position);
        Assert.Equal(1100, window.Width);
        Assert.Equal(720, window.Height);
        window.Close();
    }

    /// <summary>
    /// A rectangle in pixels becomes a window size in device-independent units, so a scaled screen is not overfilled.
    /// </summary>
    [AvaloniaFact]
    public void Moving_to_a_rectangle_divides_by_the_screen_scaling()
    {
        var window = new MainWindow();
        window.Show();
        var scaling = new AvaloniaDisplayLayout(window.Screens).Screens[0].Scale;

        WindowPlacement.MoveTo(window, new ScreenRect(0, 0, 1200, 800));

        Assert.Equal(1200 / scaling, window.Width, 3);
        Assert.Equal(800 / scaling, window.Height, 3);
        window.Close();
    }

    /// <summary>
    /// The logo and the product name use the larger header sizes, and the picker shows a monitor icon.
    /// </summary>
    [AvaloniaFact]
    public void Header_has_a_large_logo_and_name_and_a_picker_with_an_icon()
    {
        var window = new MainWindow();
        window.Show();

        Assert.Equal(40, Named<PathIcon>(window, "PART_Logo").Width);
        Assert.Equal(20, Named<TextBlock>(window, "PART_AppName").FontSize);
        Assert.NotNull(Named<PathIcon>(window, "PART_DisplayIcon"));
        window.Close();
    }

    /// <summary>
    /// The picker shows the current display, and a list item has square rounded corners and a bullet when selected.
    /// </summary>
    [AvaloniaFact]
    public void Picker_items_have_rounded_corners_and_a_bullet_for_the_selection()
    {
        var window = new MainWindow();
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var picker = Named<ComboBox>(window, "PART_DisplayPicker");
        Assert.NotNull(picker.SelectedItem);

        var first = new ComboBoxItem { Content = "one", IsSelected = true };
        var second = new ComboBoxItem { Content = "two" };
        var host = new StackPanel { Children = { first, second } };
        var popupWindow = new Window { Content = host, Width = 200, Height = 100 };
        popupWindow.Show();

        Assert.True(Named<Ellipse>(first, "SelectedBullet").IsVisible);
        Assert.False(Named<Ellipse>(second, "SelectedBullet").IsVisible);
        Assert.Equal(new CornerRadius(8), Named<Border>(first, "ItemRoot").CornerRadius);
        popupWindow.Close();
        window.Close();
    }

    /// <summary>
    /// Picking a display stores that screen, and a stored choice selects it in the picker.
    /// </summary>
    [AvaloniaFact]
    public void Picker_selection_stores_the_audience_screen_and_follows_the_setting()
    {
        var store = new MemorySettings();
        var window = new MainWindow();
        window.UseScreenSelection(store);
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var title = window.FindControl<TitleBar>("TitleBar")!;
        var primary = new DisplayScreen("primary", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1);
        var second = new DisplayScreen("second", 1920, 0, 1920, 1080, 1920, 0, 1920, 1040, false, 1);
        title.SelectedScreen = null;
        title.Screens = new[] { primary, second };
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var picker = Named<ComboBox>(window, "PART_DisplayPicker");
        Assert.Equal("second", ((DisplayScreen)picker.SelectedItem!).Id);
        Assert.Equal(string.Empty, store.GetSetting(SettingKeys.SelectedScreen));

        picker.SelectedItem = primary;

        Assert.Equal("primary", store.GetSetting(SettingKeys.SelectedScreen));
        store.SetSetting(SettingKeys.SelectedScreen, "second");
        Assert.Equal("second", ((DisplayScreen)picker.SelectedItem!).Id);
        window.Close();
    }

    /// <summary>
    /// The settings dropdown writes the audience screen when its selection changes.
    /// </summary>
    [AvaloniaFact]
    public void Settings_screen_dropdown_stores_the_selection()
    {
        var store = new MemorySettings();
        var primary = new DisplayScreen("primary", 0, 0, 1920, 1080, 0, 0, 1920, 1040, true, 1);
        var second = new DisplayScreen("second", 1920, 0, 1920, 1080, 1920, 0, 1920, 1040, false, 1);
        var page = new ScreenSettingsViewModel(store, new FixedLayout(primary, second));
        var view = new ScreenSettingsView { DataContext = page };
        var window = new Window { Content = view, Width = 400, Height = 200 };
        window.Show();

        var combo = view.GetVisualDescendants().OfType<ComboBox>().Single();
        Assert.Equal("second", ((ScreenOption)combo.SelectedItem!).Id);
        combo.SelectedItem = page.Screens.Single(screen => screen.Id == "primary");

        Assert.Equal("primary", store.GetSetting(SettingKeys.SelectedScreen));
        window.Close();
    }

    /// <summary>
    /// The playlist pills match v1: a rounded surface, soft semibold text, and a primary fill while on.
    /// </summary>
    [AvaloniaFact]
    public void Playlist_header_uses_soft_text_and_rounded_buttons()
    {
        var window = new MainWindow();
        window.Show();

        var title = Named<TextBlock>(window, "PART_TitleText");
        Assert.Equal(Resource("TextSecondary"), ((ISolidColorBrush)title.Foreground!).Color);
        var clear = Named<Button>(window, "PART_Clear");
        Assert.Equal(new CornerRadius(12), clear.CornerRadius);
        Assert.Equal(Resource("TextSecondary"), ((ISolidColorBrush)clear.Foreground!).Color);
        Assert.Equal(Resource("ItemBackground"), ((ISolidColorBrush)clear.Background!).Color);
        Assert.Equal(Resource("BorderColor"), ((ISolidColorBrush)clear.BorderBrush!).Color);
        Assert.Equal(FontWeight.SemiBold, clear.FontWeight);

        var crossfade = Named<ToggleButton>(window, "PART_Crossfade");
        var shuffle = Named<ToggleButton>(window, "PART_Shuffle");
        Assert.Equal(new CornerRadius(12), crossfade.CornerRadius);
        Assert.Equal(new CornerRadius(12), shuffle.CornerRadius);
        crossfade.IsChecked = true;
        window.UpdateLayout();
        Assert.Equal(Resource("Primary"), ((ISolidColorBrush)crossfade.Background!).Color);
        Assert.Equal(Resource("OnPrimary"), ((ISolidColorBrush)crossfade.Foreground!).Color);
        Assert.False(shuffle.IsChecked);
        window.Close();
    }

    /// <summary>
    /// The playlist header keeps the note and label in one group, and open and save in another.
    /// </summary>
    [AvaloniaFact]
    public void Playlist_header_separates_the_title_from_open_and_save()
    {
        var window = new MainWindow();
        window.Show();
        window.UpdateLayout();

        var title = Named<Control>(window, "PART_Title");
        var actions = Named<Control>(window, "PART_FileActions");
        var open = Named<Button>(window, "PART_Open");
        var save = Named<Button>(window, "PART_Save");
        Assert.Same(actions, open.Parent);
        Assert.Same(actions, save.Parent);

        var titleRight = title.TranslatePoint(new Point(title.Bounds.Width, 0), window)!.Value.X;
        var actionsLeft = actions.TranslatePoint(new Point(0, 0), window)!.Value.X;
        var openRight = open.TranslatePoint(new Point(open.Bounds.Width, 0), window)!.Value.X;
        var saveLeft = save.TranslatePoint(new Point(0, 0), window)!.Value.X;
        Assert.True(actionsLeft - titleRight > saveLeft - openRight);
        window.Close();
    }

    /// <summary>
    /// A focused search box gets a blue border.
    /// </summary>
    [AvaloniaFact]
    public void Focused_search_box_has_a_blue_border()
    {
        var window = new MainWindow();
        window.Show();
        var search = window.FindControl<LibraryView>("Library")!.FindControl<TextBox>("LibrarySearch")!;
        var border = Named<Border>(search, "PART_BorderElement");
        Assert.NotEqual(Resource("Primary"), ((ISolidColorBrush)border.BorderBrush!).Color);

        search.Focus();

        Assert.True(search.IsFocused);
        Assert.Equal(Resource("Primary"), ((ISolidColorBrush)border.BorderBrush!).Color);
        window.Close();
    }

    private sealed class FixedLayout : IDisplayLayout
    {
        public FixedLayout(params DisplayScreen[] screens) => Screens = screens;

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
}
