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

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Controls;

/// <summary>
/// A hex color field that opens a saturation square and a hue bar. ColorPickerTheme places the parts.
/// </summary>
public class ColorPicker : TemplatedControl
{
    /// <summary>Gets the stored hex color.</summary>
    public static readonly StyledProperty<string> ColorProperty =
        AvaloniaProperty.Register<ColorPicker, string>(nameof(Color), "#FFFFFF", defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    /// <summary>Gets whether the picker panel is open.</summary>
    public static readonly StyledProperty<bool> IsDropDownOpenProperty =
        AvaloniaProperty.Register<ColorPicker, bool>(nameof(IsDropDownOpen));

    private Border? _sv;
    private Border? _svHue;
    private Border? _hue;
    private Border? _chip;
    private Border? _dropChip;
    private Control? _svThumb;
    private Control? _hueThumb;
    private TextBlock? _hexLabel;
    private TextBox? _hex;
    private Button? _field;
    private Popup? _popup;
    private double _hueValue;
    private double _saturation = 1;
    private double _value = 1;
    private bool _syncing;
    private bool _svDrag;
    private bool _hueDrag;

    static ColorPicker()
    {
        ColorProperty.Changed.AddClassHandler<ColorPicker>((picker, _) => picker.ApplyColor());
        IsDropDownOpenProperty.Changed.AddClassHandler<ColorPicker>((picker, _) => picker.SyncPopup());
    }

    /// <summary>Gets or sets the stored hex color.</summary>
    public string Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    /// <summary>Gets or sets whether the picker panel is open.</summary>
    public bool IsDropDownOpen
    {
        get => GetValue(IsDropDownOpenProperty);
        set => SetValue(IsDropDownOpenProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        Detach();

        _sv = e.NameScope.Find<Border>("PART_Sv");
        _svHue = e.NameScope.Find<Border>("PART_SvHue");
        _hue = e.NameScope.Find<Border>("PART_Hue");
        _chip = e.NameScope.Find<Border>("PART_Chip");
        _dropChip = e.NameScope.Find<Border>("PART_DropChip");
        _svThumb = e.NameScope.Find<Control>("PART_SvThumb");
        _hueThumb = e.NameScope.Find<Control>("PART_HueThumb");
        _hexLabel = e.NameScope.Find<TextBlock>("PART_HexLabel");
        _hex = e.NameScope.Find<TextBox>("PART_Hex");
        _field = e.NameScope.Find<Button>("PART_Field");
        _popup = e.NameScope.Find<Popup>("PART_Popup");

        if (_field is not null)
        {
            _field.Click += OnFieldClick;
            if (_popup is not null)
                _popup.PlacementTarget = _field;
        }
        if (_hex is not null)
        {
            _hex.LostFocus += OnHexLostFocus;
            _hex.KeyDown += OnHexKeyDown;
        }

        KeyDown += OnPickerKeyDown;

        if (_popup is not null)
            _popup.Closed += OnPopupClosed;

        HookSurface(_sv, OnSvPressed, OnSvMoved, OnSvReleased);
        HookSurface(_hue, OnHuePressed, OnHueMoved, OnHueReleased);

        if (_sv is not null)
            _sv.SizeChanged += OnSurfaceSizeChanged;
        if (_hue is not null)
            _hue.SizeChanged += OnSurfaceSizeChanged;

        PaintHueBar();
        ApplyColor();
        SyncPopup();
    }

    private void Detach()
    {
        if (_field is not null)
            _field.Click -= OnFieldClick;
        if (_hex is not null)
        {
            _hex.LostFocus -= OnHexLostFocus;
            _hex.KeyDown -= OnHexKeyDown;
        }

        KeyDown -= OnPickerKeyDown;

        if (_popup is not null)
            _popup.Closed -= OnPopupClosed;

        UnhookSurface(_sv, OnSvPressed, OnSvMoved, OnSvReleased);
        UnhookSurface(_hue, OnHuePressed, OnHueMoved, OnHueReleased);

        if (_sv is not null)
            _sv.SizeChanged -= OnSurfaceSizeChanged;
        if (_hue is not null)
            _hue.SizeChanged -= OnSurfaceSizeChanged;
    }

    private static void HookSurface(Border? surface, EventHandler<PointerPressedEventArgs> pressed, EventHandler<PointerEventArgs> moved, EventHandler<PointerReleasedEventArgs> released)
    {
        if (surface is null)
            return;

        surface.PointerPressed += pressed;
        surface.PointerMoved += moved;
        surface.PointerReleased += released;
    }

    private static void UnhookSurface(Border? surface, EventHandler<PointerPressedEventArgs> pressed, EventHandler<PointerEventArgs> moved, EventHandler<PointerReleasedEventArgs> released)
    {
        if (surface is null)
            return;

        surface.PointerPressed -= pressed;
        surface.PointerMoved -= moved;
        surface.PointerReleased -= released;
    }

    private void OnFieldClick(object? sender, RoutedEventArgs e) => IsDropDownOpen = !IsDropDownOpen;

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        if (IsDropDownOpen)
            IsDropDownOpen = false;
    }

    private void SyncPopup()
    {
        if (_popup is not null && _popup.IsOpen != IsDropDownOpen)
            _popup.IsOpen = IsDropDownOpen;
        if (IsDropDownOpen)
            Focus();
    }

    private void OnHexLostFocus(object? sender, RoutedEventArgs e) => CommitHex();

    private void OnHexKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            IsDropDownOpen = false;
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter)
            return;

        CommitHex();
        e.Handled = true;
    }

    private void OnPickerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !IsDropDownOpen)
            return;

        IsDropDownOpen = false;
        e.Handled = true;
    }

    private void CommitHex()
    {
        if (_hex is null)
            return;

        var color = HexColor.Normalize(_hex.Text);
        if (color is null)
        {
            _hex.Text = Color;
            return;
        }

        Color = color;
    }

    private void OnSvPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_sv is null || !e.GetCurrentPoint(_sv).Properties.IsLeftButtonPressed)
            return;

        _svDrag = true;
        e.Pointer.Capture(_sv);
        ReadSaturationValue(e.GetPosition(_sv));
        e.Handled = true;
    }

    private void OnSvMoved(object? sender, PointerEventArgs e)
    {
        if (!_svDrag || _sv is null)
            return;

        ReadSaturationValue(e.GetPosition(_sv));
        e.Handled = true;
    }

    private void OnSvReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_svDrag)
            return;

        _svDrag = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnHuePressed(object? sender, PointerPressedEventArgs e)
    {
        if (_hue is null || !e.GetCurrentPoint(_hue).Properties.IsLeftButtonPressed)
            return;

        _hueDrag = true;
        e.Pointer.Capture(_hue);
        ReadHue(e.GetPosition(_hue));
        e.Handled = true;
    }

    private void OnHueMoved(object? sender, PointerEventArgs e)
    {
        if (!_hueDrag || _hue is null)
            return;

        ReadHue(e.GetPosition(_hue));
        e.Handled = true;
    }

    private void OnHueReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_hueDrag)
            return;

        _hueDrag = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnSurfaceSizeChanged(object? sender, SizeChangedEventArgs e) => PlaceThumbs();

    private void ReadSaturationValue(Point point)
    {
        if (_sv is null || _sv.Bounds.Width <= 0 || _sv.Bounds.Height <= 0)
            return;

        _saturation = Clamp01(point.X / _sv.Bounds.Width);
        _value = Clamp01(1 - (point.Y / _sv.Bounds.Height));
        PublishHsv();
    }

    private void ReadHue(Point point)
    {
        if (_hue is null || _hue.Bounds.Width <= 0)
            return;

        _hueValue = Clamp01(point.X / _hue.Bounds.Width) * 360;
        PublishHsv();
    }

    private void PublishHsv()
    {
        OverlayHsv.HsvToRgb(_hueValue, _saturation, _value, out var red, out var green, out var blue);
        var hex = OverlayHsv.ToHex(red, green, blue);
        _syncing = true;
        Color = hex;
        _syncing = false;
        PaintPreview(hex);
        PaintSaturationSquare();
        PlaceThumbs();
    }

    private void ApplyColor()
    {
        var hex = HexColor.Normalize(Color) ?? "#FFFFFF";
        if (!_syncing && OverlayHsv.TryParseRgb(hex, out var red, out var green, out var blue))
        {
            OverlayHsv.RgbToHsv(red, green, blue, out var hue, out var saturation, out var value);
            if (saturation > 0)
                _hueValue = hue;
            _saturation = saturation;
            _value = value;
        }

        PaintPreview(hex);
        PaintSaturationSquare();
        PlaceThumbs();
        if (_hex is not null && _hex.Text != hex)
            _hex.Text = hex;
        if (_hexLabel is not null)
            _hexLabel.Text = hex;
    }

    private void PaintPreview(string hex)
    {
        if (!OverlayHsv.TryParseRgb(hex, out var red, out var green, out var blue))
            return;

        var brush = new SolidColorBrush(Avalonia.Media.Color.FromRgb(red, green, blue));
        if (_chip is not null)
            _chip.Background = brush;
        if (_dropChip is not null)
            _dropChip.Background = brush;
    }

    private void PaintHueBar()
    {
        if (_hue is null)
            return;

        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative)
        };
        for (var stop = 0; stop <= 6; stop++)
        {
            OverlayHsv.HsvToRgb(stop * 60, 1, 1, out var red, out var green, out var blue);
            brush.GradientStops.Add(new GradientStop(Avalonia.Media.Color.FromRgb(red, green, blue), stop / 6d));
        }

        _hue.Background = brush;
    }

    private void PaintSaturationSquare()
    {
        if (_svHue is null)
            return;

        OverlayHsv.HsvToRgb(_hueValue, 1, 1, out var red, out var green, out var blue);
        _svHue.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Colors.White, 0),
                new GradientStop(Avalonia.Media.Color.FromRgb(red, green, blue), 1)
            }
        };
    }

    private void PlaceThumbs()
    {
        if (_sv is not null && _svThumb is not null && _sv.Bounds.Width > 0 && _sv.Bounds.Height > 0)
        {
            var x = (_saturation * _sv.Bounds.Width) - (_svThumb.Bounds.Width / 2);
            var y = ((1 - _value) * _sv.Bounds.Height) - (_svThumb.Bounds.Height / 2);
            Canvas.SetLeft(_svThumb, x);
            Canvas.SetTop(_svThumb, y);
        }

        if (_hue is not null && _hueThumb is not null && _hue.Bounds.Width > 0)
        {
            var x = ((_hueValue / 360d) * _hue.Bounds.Width) - (_hueThumb.Bounds.Width / 2);
            var y = (_hue.Bounds.Height - _hueThumb.Bounds.Height) / 2;
            Canvas.SetLeft(_hueThumb, x);
            Canvas.SetTop(_hueThumb, y);
        }
    }

    private static double Clamp01(double value)
    {
        if (value < 0)
            return 0;
        if (value > 1)
            return 1;
        return value;
    }
}
