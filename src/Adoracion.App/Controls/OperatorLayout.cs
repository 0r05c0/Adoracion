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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Controls;

/// <summary>
/// The operator window frame. OperatorLayoutTheme decides where the four regions sit.
/// </summary>
public class OperatorLayout : TemplatedControl
{
    private Control? _libraryPreview;

    /// <summary>Gets or sets the title bar.</summary>
    public static readonly StyledProperty<object?> TitleBarContentProperty =
        AvaloniaProperty.Register<OperatorLayout, object?>(nameof(TitleBarContent));

    /// <summary>Gets or sets the library.</summary>
    public static readonly StyledProperty<object?> LibraryContentProperty =
        AvaloniaProperty.Register<OperatorLayout, object?>(nameof(LibraryContent));

    /// <summary>Gets or sets the playlist.</summary>
    public static readonly StyledProperty<object?> PlaylistContentProperty =
        AvaloniaProperty.Register<OperatorLayout, object?>(nameof(PlaylistContent));

    /// <summary>Gets or sets the transport.</summary>
    public static readonly StyledProperty<object?> TransportContentProperty =
        AvaloniaProperty.Register<OperatorLayout, object?>(nameof(TransportContent));

    /// <summary>Gets or sets the title bar.</summary>
    public object? TitleBarContent
    {
        get => GetValue(TitleBarContentProperty);
        set => SetValue(TitleBarContentProperty, value);
    }

    /// <summary>Gets or sets the library.</summary>
    public object? LibraryContent
    {
        get => GetValue(LibraryContentProperty);
        set => SetValue(LibraryContentProperty, value);
    }

    /// <summary>Gets or sets the playlist.</summary>
    public object? PlaylistContent
    {
        get => GetValue(PlaylistContentProperty);
        set => SetValue(PlaylistContentProperty, value);
    }

    /// <summary>Gets or sets the transport.</summary>
    public object? TransportContent
    {
        get => GetValue(TransportContentProperty);
        set => SetValue(TransportContentProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_libraryPreview is not null)
            _libraryPreview.PointerPressed -= OnLibraryPreviewPressed;

        _libraryPreview = e.NameScope.Find<Control>("PART_LibraryPreview");
        if (_libraryPreview is not null)
            _libraryPreview.PointerPressed += OnLibraryPreviewPressed;
    }

    private void OnLibraryPreviewPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_libraryPreview is null || !e.GetCurrentPoint(_libraryPreview).Properties.IsLeftButtonPressed)
            return;

        if (DataContext is not PlayerViewModel player)
            return;

        player.TogglePreviewCommand.Execute(null);
        e.Handled = true;
    }
}
