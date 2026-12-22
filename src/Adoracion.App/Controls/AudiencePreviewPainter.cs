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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Media;

namespace Adoracion.App.Controls;

/// <summary>
/// Paints the audience picture on an operator preview: a still, a video frame, or the idle wallpaper and verse.
/// </summary>
public static class AudiencePreviewPainter
{
    /// <summary>
    /// Paints <paramref name="preview"/> from the audience state.
    /// </summary>
    /// <param name="preview">The surface that shows the picture.</param>
    /// <param name="host">The border that holds the idle image and the verse. Null skips idle paint.</param>
    /// <param name="renderScaling">The window scale used to decode the idle wallpaper.</param>
    /// <param name="audience">The audience state. Null paints the idle screen.</param>
    /// <param name="overlay">The idle wallpaper and verse. Null leaves the idle layer hidden.</param>
    /// <param name="lastFrame">The newest video frame, when one is held.</param>
    /// <param name="fallbackWidth">Width used before the host has been measured.</param>
    /// <param name="fallbackHeight">Height used before the host has been measured.</param>
    public static void Paint(
        VideoSurface preview,
        Border? host,
        double renderScaling,
        AudienceViewModel? audience,
        AudienceOverlayViewModel? overlay,
        VideoFrame? lastFrame,
        double fallbackWidth,
        double fallbackHeight)
    {
        ArgumentNullException.ThrowIfNull(preview);

        var still = audience?.MiniaturePath;
        if (!string.IsNullOrWhiteSpace(still))
        {
            HideIdle(host);
            preview.ShowStill(still);
            return;
        }

        if (lastFrame is not null && (audience is null || audience.IsVideoVisible))
        {
            HideIdle(host);
            preview.ClearStill();
            preview.PresentPreview(lastFrame);
            return;
        }

        if (audience?.IsVideoVisible == true)
        {
            HideIdle(host);
            preview.ClearStill();
            return;
        }

        preview.Clear();
        if (audience is null || !audience.CoversIdle)
            ShowIdle(host, overlay, renderScaling, fallbackWidth, fallbackHeight);
        else
            HideIdle(host);
    }

    private static void ShowIdle(
        Border? host,
        AudienceOverlayViewModel? overlay,
        double renderScaling,
        double fallbackWidth,
        double fallbackHeight)
    {
        if (host is null || overlay is null)
            return;

        var idle = host.GetVisualDescendants().OfType<ImageViewer>().FirstOrDefault();
        var caption = host.GetVisualDescendants().OfType<AudienceCaption>().FirstOrDefault();
        var width = host.Bounds.Width > 0 ? host.Bounds.Width : fallbackWidth;
        var height = host.Bounds.Height > 0 ? host.Bounds.Height : fallbackHeight;
        if (idle is not null)
        {
            if (overlay.BackgroundPath is { Length: > 0 } path)
            {
                var scale = renderScaling <= 0 ? 1 : renderScaling;
                idle.SetImage(path, Math.Max(1, (int)Math.Round(width * scale)));
                idle.IsVisible = idle.DecodedWidth > 0;
            }
            else
            {
                idle.Clear();
                idle.IsVisible = false;
            }
        }

        if (caption is null)
            return;

        // The miniature is a small copy of the audience frame, so the verse uses the same placement at that size.
        var place = AudienceTextPlacement.For(overlay.Position, width, height);
        var textScale = height / 600d;
        caption.Text = overlay.Text;
        caption.FontSize = Math.Max(7, overlay.FontSize * textScale);
        caption.MaxLineWidth = Math.Max(1, width - place.Left - place.Right);
        caption.CaptionColor = overlay.TextColor;
        caption.TextAlpha = overlay.TextAlpha;
        caption.ShowBorder = overlay.Border;
        caption.LineAlignment = overlay.Position switch
        {
            "TopLeft" or "CenterLeft" or "BottomLeft" => Avalonia.Media.TextAlignment.Left,
            "TopRight" or "CenterRight" or "BottomRight" => Avalonia.Media.TextAlignment.Right,
            _ => Avalonia.Media.TextAlignment.Center
        };
        caption.HorizontalAlignment = place.Horizontal switch
        {
            "Left" => Avalonia.Layout.HorizontalAlignment.Left,
            "Right" => Avalonia.Layout.HorizontalAlignment.Right,
            _ => Avalonia.Layout.HorizontalAlignment.Center
        };
        caption.VerticalAlignment = place.Vertical switch
        {
            "Top" => Avalonia.Layout.VerticalAlignment.Top,
            "Bottom" => Avalonia.Layout.VerticalAlignment.Bottom,
            _ => Avalonia.Layout.VerticalAlignment.Center
        };
        caption.Margin = new Thickness(place.Left, place.Top, place.Right, place.Bottom);
        caption.ShowShadow = overlay.Shadow;
        caption.ShadowColor = overlay.ShadowColor;
        caption.ShadowBlur = overlay.ShadowBlur * textScale;
        caption.ShadowDepth = overlay.ShadowDepth * textScale;
        caption.ShadowOpacity = overlay.ShadowOpacity;
        caption.IsVisible = true;
    }

    private static void HideIdle(Border? host)
    {
        if (host is null)
            return;

        var idle = host.GetVisualDescendants().OfType<ImageViewer>().FirstOrDefault();
        if (idle is not null)
        {
            idle.Clear();
            idle.IsVisible = false;
        }

        var caption = host.GetVisualDescendants().OfType<AudienceCaption>().FirstOrDefault();
        if (caption is not null)
            caption.IsVisible = false;
    }
}
