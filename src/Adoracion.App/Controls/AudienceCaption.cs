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
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Adoracion.App.Controls;

/// <summary>
/// Paints the audience sentence. Color, size, outline, and shadow come from the operator's appearance settings.
/// </summary>
public class AudienceCaption : Control
{
    /// <summary>Gets the text property.</summary>
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<AudienceCaption, string?>(nameof(Text), string.Empty);

    /// <summary>Gets the font size property.</summary>
    public static readonly StyledProperty<double> FontSizeProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(FontSize), 45);

    /// <summary>Gets the hex color property.</summary>
    public static readonly StyledProperty<string?> CaptionColorProperty =
        AvaloniaProperty.Register<AudienceCaption, string?>(nameof(CaptionColor), "#FFFFFF");

    /// <summary>Gets the text alpha property. The value is a percent from 0 to 100.</summary>
    public static readonly StyledProperty<double> TextAlphaProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(TextAlpha), 100);

    /// <summary>Gets the outline property.</summary>
    public static readonly StyledProperty<bool> ShowBorderProperty =
        AvaloniaProperty.Register<AudienceCaption, bool>(nameof(ShowBorder));

    /// <summary>Gets the line alignment property.</summary>
    public static readonly StyledProperty<TextAlignment> LineAlignmentProperty =
        AvaloniaProperty.Register<AudienceCaption, TextAlignment>(nameof(LineAlignment), TextAlignment.Left);

    /// <summary>Gets the shadow property.</summary>
    public static readonly StyledProperty<bool> ShowShadowProperty =
        AvaloniaProperty.Register<AudienceCaption, bool>(nameof(ShowShadow));

    /// <summary>Gets the shadow color property.</summary>
    public static readonly StyledProperty<string?> ShadowColorProperty =
        AvaloniaProperty.Register<AudienceCaption, string?>(nameof(ShadowColor), "#000000");

    /// <summary>Gets the shadow blur property.</summary>
    public static readonly StyledProperty<double> ShadowBlurProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(ShadowBlur), 20);

    /// <summary>Gets the shadow depth property.</summary>
    public static readonly StyledProperty<double> ShadowDepthProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(ShadowDepth));

    /// <summary>Gets the shadow opacity property. The value is a percent from 0 to 100.</summary>
    public static readonly StyledProperty<double> ShadowOpacityProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(ShadowOpacity), 80);

    /// <summary>Gets the wrap width. Zero leaves the sentence on one line.</summary>
    public static readonly StyledProperty<double> MaxLineWidthProperty =
        AvaloniaProperty.Register<AudienceCaption, double>(nameof(MaxLineWidth));

    static AudienceCaption()
    {
        AffectsMeasure<AudienceCaption>(TextProperty, FontSizeProperty, ShowBorderProperty, MaxLineWidthProperty);
        AffectsRender<AudienceCaption>(
            TextProperty,
            FontSizeProperty,
            CaptionColorProperty,
            TextAlphaProperty,
            ShowBorderProperty,
            LineAlignmentProperty,
            MaxLineWidthProperty);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowShadowProperty
            || change.Property == ShadowColorProperty
            || change.Property == ShadowBlurProperty
            || change.Property == ShadowDepthProperty
            || change.Property == ShadowOpacityProperty
            || change.Property == CaptionColorProperty
            || change.Property == TextAlphaProperty)
            UpdateShadow();
    }

    /// <summary>
    /// Creates a caption that does not take clicks away from the audience window.
    /// </summary>
    public AudienceCaption()
    {
        IsHitTestVisible = false;
    }

    /// <summary>Gets or sets the sentence.</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the font size.</summary>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>Gets or sets the text color as hex.</summary>
    public string? CaptionColor
    {
        get => GetValue(CaptionColorProperty);
        set => SetValue(CaptionColorProperty, value);
    }

    /// <summary>Gets or sets the text alpha percent.</summary>
    public double TextAlpha
    {
        get => GetValue(TextAlphaProperty);
        set => SetValue(TextAlphaProperty, value);
    }

    /// <summary>Gets or sets whether a black outline is drawn around the glyphs.</summary>
    public bool ShowBorder
    {
        get => GetValue(ShowBorderProperty);
        set => SetValue(ShowBorderProperty, value);
    }

    /// <summary>Gets or sets how shorter lines sit inside the block.</summary>
    public TextAlignment LineAlignment
    {
        get => GetValue(LineAlignmentProperty);
        set => SetValue(LineAlignmentProperty, value);
    }

    /// <summary>Gets or sets whether the drop shadow is on.</summary>
    public bool ShowShadow
    {
        get => GetValue(ShowShadowProperty);
        set => SetValue(ShowShadowProperty, value);
    }

    /// <summary>Gets or sets the shadow color as hex.</summary>
    public string? ShadowColor
    {
        get => GetValue(ShadowColorProperty);
        set => SetValue(ShadowColorProperty, value);
    }

    /// <summary>Gets or sets the shadow blur.</summary>
    public double ShadowBlur
    {
        get => GetValue(ShadowBlurProperty);
        set => SetValue(ShadowBlurProperty, value);
    }

    /// <summary>Gets or sets the shadow depth. Zero keeps the shadow centered, which is the v1 default.</summary>
    public double ShadowDepth
    {
        get => GetValue(ShadowDepthProperty);
        set => SetValue(ShadowDepthProperty, value);
    }

    /// <summary>Gets or sets the shadow opacity percent.</summary>
    public double ShadowOpacity
    {
        get => GetValue(ShadowOpacityProperty);
        set => SetValue(ShadowOpacityProperty, value);
    }

    /// <summary>Gets or sets the width the sentence wraps to. Zero leaves it on one line.</summary>
    public double MaxLineWidth
    {
        get => GetValue(MaxLineWidthProperty);
        set => SetValue(MaxLineWidthProperty, value);
    }

    /// <summary>Gets the color that will be painted, including the alpha percent.</summary>
    public Color FillColor => Paint(CaptionColor, TextAlpha);

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        var formatted = Build();
        if (formatted is null)
            return;

        var pad = Outline / 2;
        var geometry = formatted.BuildGeometry(new Point(pad, pad));
        if (geometry is null)
            return;

        if (ShowBorder)
        {
            context.DrawGeometry(null, new Pen
            {
                Brush = new SolidColorBrush(Paint("#000000", TextAlpha)),
                Thickness = Outline,
                LineJoin = PenLineJoin.Round,
                LineCap = PenLineCap.Round
            }, geometry);
        }

        context.DrawGeometry(new SolidColorBrush(FillColor), null, geometry);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var formatted = Build();
        if (formatted is null)
            return new Size(0, 0);

        var pad = Outline;
        return new Size(formatted.Width + pad, formatted.Height + pad);
    }

    private void UpdateShadow()
    {
        if (!ShowShadow)
        {
            Effect = null;
            return;
        }

        // v1 points DropShadowEffect at 315 degrees, which is down and to the right.
        var depth = Finite(ShadowDepth);
        var offset = depth * Math.Cos(Math.PI / 4);
        Effect = new DropShadowEffect
        {
            OffsetX = offset,
            OffsetY = offset,
            BlurRadius = Math.Max(0, Finite(ShadowBlur)),
            Color = Paint(ShadowColor, TextAlpha),
            Opacity = Math.Clamp(Finite(ShadowOpacity) / 100.0, 0, 1)
        };
    }

    private FormattedText? Build()
    {
        if (string.IsNullOrEmpty(Text))
            return null;

        var formatted = new FormattedText(
            Text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
            Math.Max(1, Finite(FontSize)),
            Brushes.Black);
        formatted.TextAlignment = LineAlignment;
        var wrap = Finite(MaxLineWidth);
        if (wrap > 0)
            formatted.MaxTextWidth = wrap;
        return formatted;
    }

    private double Outline
    {
        get
        {
            if (!ShowBorder)
                return 0;

            return Math.Clamp(Math.Max(1, Finite(FontSize)) * 0.045, 1, 12);
        }
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : 0;

    private static Color Paint(string? hex, double alphaPercent)
    {
        var color = Color.TryParse(hex, out var parsed) ? parsed : Colors.Black;
        var percent = Finite(alphaPercent);
        if (percent < 0)
            percent = 0;
        if (percent > 100)
            percent = 100;

        return Color.FromArgb((byte)(percent / 100.0 * 255.0), color.R, color.G, color.B);
    }
}
