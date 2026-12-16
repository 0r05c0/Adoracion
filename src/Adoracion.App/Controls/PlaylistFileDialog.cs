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
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    private TextBox? _editor;
    private Button? _clear;
    private bool _restoringSelector;
    private bool _pressingSelector;
    private bool _openAfterPress;
    private int _dropDownClose;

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
            _selector.AddHandler(InputElement.PointerPressedEvent, OnSelectorPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            _selector.AddHandler(InputElement.PointerReleasedEvent, OnSelectorPointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
            AttachEditor();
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
            if (_editor is not null)
                _editor.TextChanged -= OnEditorTextChanged;
            _selector.PropertyChanged -= OnSelectorPropertyChanged;
            _selector.KeyDown -= OnAcceptKey;
            _selector.RemoveHandler(InputElement.PointerPressedEvent, OnSelectorPointerPressed);
            _selector.RemoveHandler(InputElement.PointerReleasedEvent, OnSelectorPointerReleased);
        }

        _editor = null;

        if (_clear is not null)
            _clear.Click -= OnClearName;
    }

    private void OnPreviewPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem item)
            item.Classes.Set("preview", true);
    }

    private void AttachEditor()
    {
        if (_selector is null)
            return;

        var editor = _selector.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        if (ReferenceEquals(editor, _editor))
            return;

        if (_editor is not null)
            _editor.TextChanged -= OnEditorTextChanged;

        _editor = editor;
        if (_editor is not null)
            _editor.TextChanged += OnEditorTextChanged;
    }

    private void OnEditorTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_restoringSelector || _selector is null || _editor is null)
            return;

        // A cleared selection writes an empty value over the characters still in the editor.
        if (!string.IsNullOrEmpty(_editor.Text) && string.IsNullOrEmpty(_selector.Text))
            RestoreSelectorText();
    }

    private void OnSelectorPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_selector is null || !e.GetCurrentPoint(_selector).Properties.IsLeftButtonPressed)
            return;

        _pressingSelector = true;
        _openAfterPress = !_selector.IsDropDownOpen;
    }

    private void OnSelectorPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var selector = _selector;
        var open = _openAfterPress && selector is not null && !selector.IsDropDownOpen && selector.IsKeyboardFocusWithin;
        _pressingSelector = false;
        _openAfterPress = false;
        if (open && selector is not null)
            selector.IsDropDownOpen = true;
    }

    private void OnSelectorPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ComboBox.IsDropDownOpenProperty && change.NewValue is false)
            NoteDropDownClosed();

        // Opening during the pointer press, or while the list is closing, writes IsDropDownOpen
        // through the popup's two-way IsOpen binding and overflows the stack.
        if (change.Property == InputElement.IsFocusedProperty
            && _selector is { IsFocused: true }
            && !_pressingSelector
            && _dropDownClose == 0)
            _selector.IsDropDownOpen = true;

        if (change.Property == ComboBox.TextProperty)
        {
            AttachEditor();
            RestoreSelectorText();
        }
    }

    private void NoteDropDownClosed()
    {
        var generation = ++_dropDownClose;
        Dispatcher.UIThread.Post(() =>
        {
            if (_dropDownClose == generation)
                _dropDownClose = 0;
        }, DispatcherPriority.Background);
    }

    private void RestoreSelectorText()
    {
        AttachEditor();
        if (_restoringSelector || _selector is null || _editor is null)
            return;

        if (!string.IsNullOrEmpty(_selector.Text) || string.IsNullOrEmpty(_editor.Text))
            return;

        _restoringSelector = true;
        _selector.Text = _editor.Text;
        _restoringSelector = false;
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
