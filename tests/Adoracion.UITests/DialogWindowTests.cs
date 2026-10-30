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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// Opens the dialog without a desktop session.
/// </summary>
public class DialogWindowTests
{
    /// <summary>
    /// The default button is OK.
    /// </summary>
    [AvaloniaFact]
    public void Default_button_is_ok()
    {
        var dialog = new DialogWindow();
        dialog.Configure("Confirm", "Remove this hymn?", showCancel: true);
        dialog.Show();

        var accept = dialog.FindControl<Button>("AcceptButton");
        Assert.NotNull(accept);
        Assert.Equal("OK", accept.Content);
        Assert.True(accept.IsDefault);
        dialog.Close();
    }
}
