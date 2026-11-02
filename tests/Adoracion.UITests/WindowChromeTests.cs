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

using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using Adoracion.App.Views;
using Adoracion.Core.Displays;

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
    /// The playlist title is soft gray, and the pills are rounded rectangles in the same soft gray.
    /// </summary>
    [AvaloniaFact]
    public void Playlist_header_uses_soft_text_and_rounded_buttons()
    {
        var window = new MainWindow();
        window.Show();

        var title = Named<TextBlock>(window, "PART_TitleText");
        Assert.Equal(Resource("TextSecondary"), ((ISolidColorBrush)title.Foreground!).Color);
        var clear = Named<Button>(window, "PART_Clear");
        Assert.Equal(new CornerRadius(8), clear.CornerRadius);
        Assert.Equal(Resource("TextSecondary"), ((ISolidColorBrush)clear.Foreground!).Color);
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
}
