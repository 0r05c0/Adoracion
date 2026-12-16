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
using System.ComponentModel;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// Audience overlay text and background image. The preview follows the stored image path.
/// </summary>
public partial class TextWallpaperView : UserControl
{
    private TextWallpaperViewModel? _page;
    private Bitmap? _preview;

    /// <summary>
    /// Creates the text and wallpaper page.
    /// </summary>
    public TextWallpaperView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
    }

    private void Hook()
    {
        if (_page is not null)
            _page.PropertyChanged -= OnPageChanged;

        _page = DataContext as TextWallpaperViewModel;
        if (_page is not null)
            _page.PropertyChanged += OnPageChanged;

        ShowPreview();
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TextWallpaperViewModel.BackgroundPath) or null)
            ShowPreview();
    }

    private void ShowPreview()
    {
        if (Preview is null)
            return;

        Bitmap? next = null;
        var path = _page?.BackgroundPath;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                next = new Bitmap(path);
            }
            catch (IOException)
            {
                next = null;
            }
            catch (UnauthorizedAccessException)
            {
                next = null;
            }
            catch (ArgumentException)
            {
                next = null;
            }
            catch (NotSupportedException)
            {
                next = null;
            }
        }

        Preview.Source = next;
        _preview?.Dispose();
        _preview = next;
    }
}
