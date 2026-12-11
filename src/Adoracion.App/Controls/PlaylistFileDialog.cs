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
/// The save and open playlist dialog. PlaylistFileDialogTheme places the name, the preview, and the buttons.
/// </summary>
public class PlaylistFileDialog : TemplatedControl
{
    private ListBox? _preview;
    private TextBox? _name;
    private ComboBox? _selector;
    private Button? _clear;

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        Detach();
        base.OnApplyTemplate(e);
        _preview = e.NameScope.Find<ListBox>("PART_Preview");
        _name = e.NameScope.Find<TextBox>("PART_Name");
        _selector = e.NameScope.Find<ComboBox>("PART_Selector");
        _clear = e.NameScope.Find<Button>("PART_ClearName");
        if (_preview is not null)
            _preview.ContainerPrepared += OnPreviewPrepared;
        if (_name is not null)
            _name.KeyDown += OnAcceptKey;
        if (_selector is not null)
        {
            _selector.PropertyChanged += OnSelectorPropertyChanged;
            _selector.KeyDown += OnAcceptKey;
        }

        if (_clear is not null)
            _clear.Click += OnClearName;

        if (DataContext is PlaylistFileViewModel { IsSaveMode: true })
            _name?.Focus();
    }

    private void Detach()
    {
        if (_preview is not null)
            _preview.ContainerPrepared -= OnPreviewPrepared;
        if (_name is not null)
            _name.KeyDown -= OnAcceptKey;
        if (_selector is not null)
        {
            _selector.PropertyChanged -= OnSelectorPropertyChanged;
            _selector.KeyDown -= OnAcceptKey;
        }

        if (_clear is not null)
            _clear.Click -= OnClearName;
    }

    private void OnPreviewPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem item)
            item.Classes.Set("preview", true);
    }

    private void OnSelectorPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == InputElement.IsFocusedProperty && _selector?.IsFocused == true)
            _selector.IsDropDownOpen = true;
    }

    private void OnClearName(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _name?.Focus();

    private void OnAcceptKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not PlaylistFileViewModel files || !files.CanAccept)
            return;

        e.Handled = true;
        _ = files.AcceptCommand.ExecuteAsync(null);
    }
}
