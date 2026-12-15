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
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views;

/// <summary>
/// Names a playlist or opens a saved one. The layout lives in PlaylistFileDialogTheme.
/// </summary>
public partial class PlaylistFileWindow : Window
{
    private PlaylistFileViewModel? _files;

    /// <summary>
    /// Creates the dialog.
    /// </summary>
    public PlaylistFileWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BindFiles();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        if (_files is not null)
            _files.Completed -= OnCompleted;

        base.OnClosed(e);
    }

    private void BindFiles()
    {
        if (_files is not null)
            _files.Completed -= OnCompleted;

        _files = DataContext as PlaylistFileViewModel;
        if (_files is not null)
            _files.Completed += OnCompleted;
    }

    private void OnCompleted(bool accepted) => Close(accepted);
}
