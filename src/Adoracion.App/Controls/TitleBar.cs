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

using System.Collections;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Adoracion.App.Controls;

/// <summary>
/// The operator title bar. Dragging PART_DragArea moves the window. A missing part is ignored.
/// </summary>
public class TitleBar : TemplatedControl
{
    /// <summary>Minimizes the window.</summary>
    public static readonly StyledProperty<ICommand?> MinimizeCommandProperty =
        AvaloniaProperty.Register<TitleBar, ICommand?>(nameof(MinimizeCommand));

    /// <summary>Maximizes or restores the window.</summary>
    public static readonly StyledProperty<ICommand?> MaximizeCommandProperty =
        AvaloniaProperty.Register<TitleBar, ICommand?>(nameof(MaximizeCommand));

    /// <summary>Closes the window.</summary>
    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<TitleBar, ICommand?>(nameof(CloseCommand));

    /// <summary>Opens settings.</summary>
    public static readonly StyledProperty<ICommand?> OpenSettingsCommandProperty =
        AvaloniaProperty.Register<TitleBar, ICommand?>(nameof(OpenSettingsCommand));

    /// <summary>The displays in the picker.</summary>
    public static readonly StyledProperty<IEnumerable?> ScreensProperty =
        AvaloniaProperty.Register<TitleBar, IEnumerable?>(nameof(Screens));

    private Control? _drag;
    private ComboBox? _picker;

    /// <summary>Gets or sets the minimize command.</summary>
    public ICommand? MinimizeCommand
    {
        get => GetValue(MinimizeCommandProperty);
        set => SetValue(MinimizeCommandProperty, value);
    }

    /// <summary>Gets or sets the maximize command.</summary>
    public ICommand? MaximizeCommand
    {
        get => GetValue(MaximizeCommandProperty);
        set => SetValue(MaximizeCommandProperty, value);
    }

    /// <summary>Gets or sets the close command.</summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>Gets or sets the settings command.</summary>
    public ICommand? OpenSettingsCommand
    {
        get => GetValue(OpenSettingsCommandProperty);
        set => SetValue(OpenSettingsCommandProperty, value);
    }

    /// <summary>Gets or sets the display list.</summary>
    public IEnumerable? Screens
    {
        get => GetValue(ScreensProperty);
        set => SetValue(ScreensProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_drag is not null)
            _drag.PointerPressed -= OnDragPressed;

        _drag = e.NameScope.Find<Control>("PART_DragArea");
        if (_drag is not null)
            _drag.PointerPressed += OnDragPressed;

        _picker = e.NameScope.Find<ComboBox>("PART_DisplayPicker");
        SelectCurrentDisplay();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScreensProperty)
            SelectCurrentDisplay();
    }

    private void SelectCurrentDisplay()
    {
        if (_picker is null || _picker.SelectedItem is not null || Screens is null)
            return;

        var all = Screens.Cast<object>().ToList();
        _picker.SelectedItem = all.OfType<Adoracion.Core.Displays.DisplayScreen>().FirstOrDefault(screen => screen.IsPrimary)
            ?? all.FirstOrDefault();
    }

    private void OnDragPressed(object? sender, PointerPressedEventArgs e)
    {
        var window = TopLevel.GetTopLevel(this) as Window;
        if (window is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (e.ClickCount == 2)
        {
            MaximizeCommand?.Execute(null);
            e.Handled = true;
            return;
        }

        window.BeginMoveDrag(e);
    }
}
