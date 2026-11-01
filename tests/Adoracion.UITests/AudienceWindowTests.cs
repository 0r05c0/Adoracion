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
using Adoracion.App.ViewModels;
using Adoracion.App.Views;

namespace Adoracion.UITests;

/// <summary>
/// The audience window shows the image control or the video surface, not both.
/// </summary>
public class AudienceWindowTests
{
    /// <summary>
    /// The image control is visible only while an image is showing. The surface is visible only for video.
    /// </summary>
    [AvaloniaFact]
    public void Image_and_video_controls_follow_the_state()
    {
        var image = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(image, [0x89, 0x50, 0x4E, 0x47]);
        try
        {
            var audience = new AudienceViewModel();
            var window = new MediaWindow { DataContext = audience };
            window.Show();

            audience.Show(image);
            Assert.True(window.FindControl<Control>("ImgViewer")!.IsVisible);
            Assert.False(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);

            audience.Show("sermon.mp4");
            Assert.False(window.FindControl<Control>("ImgViewer")!.IsVisible);
            Assert.True(window.FindControl<Control>("VideoSurfaceControl")!.IsVisible);
            window.Close();
        }
        finally
        {
            File.Delete(image);
        }
    }
}
