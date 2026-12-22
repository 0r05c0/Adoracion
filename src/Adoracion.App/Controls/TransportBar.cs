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

using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Controls;

/// <summary>
/// The transport strip. TransportBarTheme decides the button order. Playback bindings use the player view model.
/// </summary>
public class TransportBar : TemplatedControl
{
    private Control? _levels;
    private Control? _preview;

    /// <summary>Plays the previous playlist row.</summary>
    public static readonly StyledProperty<ICommand?> PreviousCommandProperty =
        AvaloniaProperty.Register<TransportBar, ICommand?>(nameof(PreviousCommand));

    /// <summary>Plays the next playlist row.</summary>
    public static readonly StyledProperty<ICommand?> NextCommandProperty =
        AvaloniaProperty.Register<TransportBar, ICommand?>(nameof(NextCommand));

    /// <summary>Gets or sets the previous command.</summary>
    public ICommand? PreviousCommand
    {
        get => GetValue(PreviousCommandProperty);
        set => SetValue(PreviousCommandProperty, value);
    }

    /// <summary>Gets or sets the next command.</summary>
    public ICommand? NextCommand
    {
        get => GetValue(NextCommandProperty);
        set => SetValue(NextCommandProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_levels is not null)
            _levels.PointerPressed -= OnLevelsPressed;
        if (_preview is not null)
            _preview.PointerPressed -= OnPreviewPressed;

        _levels = e.NameScope.Find<Control>("PART_Levels");
        if (_levels is not null)
            _levels.PointerPressed += OnLevelsPressed;

        _preview = e.NameScope.Find<Control>("PART_Preview");
        if (_preview is not null)
            _preview.PointerPressed += OnPreviewPressed;
    }

    private void OnLevelsPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_levels is null || !e.GetCurrentPoint(_levels).Properties.IsLeftButtonPressed)
            return;

        if (DataContext is not PlayerViewModel player)
            return;

        player.ToggleCardTimeCommand.Execute(null);
        e.Handled = true;
    }

    private void OnPreviewPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_preview is null || !e.GetCurrentPoint(_preview).Properties.IsLeftButtonPressed)
            return;

        if (DataContext is not PlayerViewModel player)
            return;

        player.TogglePreviewCommand.Execute(null);
        e.Handled = true;
    }
}
