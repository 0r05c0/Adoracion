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

using QRCoder;

namespace Adoracion.App.Services;

/// <summary>
/// Draws a QR code as PNG bytes. The settings page shows those bytes. Tests assert the text, not the pixels.
/// </summary>
public static class QrImages
{
    /// <summary>
    /// Encodes <paramref name="text"/> as a PNG.
    /// </summary>
    /// <param name="text">The URL or the Wi-Fi payload.</param>
    /// <returns>The PNG bytes.</returns>
    public static byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(8);
    }
}
