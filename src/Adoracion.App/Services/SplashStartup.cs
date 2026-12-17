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
using System.Threading;

namespace Adoracion.App.Services;

/// <summary>
/// The startup steps the splash names. Win32 and X11 both paint <see cref="Current"/>.
/// Themes are not loaded yet, so the colors are the fixed splash gradient.
/// </summary>
internal static class SplashStartup
{
    /// <summary>Gets the step for loading Avalonia.</summary>
    internal const int Avalonia = 0;

    /// <summary>Gets the step for opening settings.</summary>
    internal const int Settings = 1;

    /// <summary>Gets the step for applying the saved theme.</summary>
    internal const int Theme = 2;

    /// <summary>Gets the step for building the operator interface.</summary>
    internal const int Interface = 3;

    /// <summary>Gets the step for loading the media library.</summary>
    internal const int Media = 4;

    /// <summary>Gets the step for the audience visualizer.</summary>
    internal const int Visualizer = 5;

    /// <summary>Gets how many steps the bar is divided into.</summary>
    internal const int Count = 6;

    private static readonly Rgb TopColor = new(100, 62, 198);
    private static readonly Rgb BottomColor = new(26, 24, 62);

    private static int _step;
    private static int _language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? 1 : 0;

    /// <summary>
    /// Remembers <paramref name="language"/> for the status line. Spanish starts with "es". Anything else is English.
    /// </summary>
    /// <param name="language">A language code such as en or es-AR.</param>
    internal static void UseLanguage(string? language)
    {
        var spanish = language is not null && language.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        Volatile.Write(ref _language, spanish ? 1 : 0);
    }

    /// <summary>
    /// Moves the bar to <paramref name="step"/>. A value outside the steps stays on the nearest one.
    /// </summary>
    /// <param name="step">One of the step constants, from <see cref="Avalonia"/> through <see cref="Visualizer"/>.</param>
    internal static void Report(int step)
    {
        if (step < 0)
            step = 0;
        if (step >= Count)
            step = Count - 1;

        Volatile.Write(ref _step, step);
    }

    /// <summary>
    /// Gets the step, the filled percent, and the status line the painters should show.
    /// </summary>
    internal static Snapshot Current
    {
        get
        {
            var step = Volatile.Read(ref _step);
            return new Snapshot(step, PercentFor(step), Text(step, Volatile.Read(ref _language) == 1 ? "es" : "en"));
        }
    }

    /// <summary>
    /// Returns how full the bar is at <paramref name="step"/>. The first step is already past zero and the last step fills the bar.
    /// </summary>
    /// <param name="step">A startup step.</param>
    /// <returns>A percent from 1 to 100.</returns>
    internal static int PercentFor(int step)
    {
        if (step < 0)
            step = 0;
        if (step >= Count)
            step = Count - 1;

        var percent = (step + 1) * 100 / Count;
        return percent < 1 ? 1 : percent;
    }

    /// <summary>
    /// Returns the status line for <paramref name="step"/> in <paramref name="language"/>.
    /// </summary>
    /// <param name="step">A startup step.</param>
    /// <param name="language">en or es. Anything else is English.</param>
    /// <returns>The sentence under the title.</returns>
    internal static string Text(int step, string? language)
    {
        var spanish = language is not null && language.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        return step switch
        {
            Settings => spanish ? "Cargando configuración..." : "Loading settings...",
            Theme => spanish ? "Aplicando tema..." : "Applying theme...",
            Interface => spanish ? "Inicializando interfaz..." : "Initializing interface...",
            Media => spanish ? "Cargando medios..." : "Loading media...",
            Visualizer => spanish ? "Preparando visualizador..." : "Preparing visualizer...",
            _ => spanish ? "Iniciando Avalonia..." : "Starting Avalonia..."
        };
    }

    /// <summary>
    /// Returns the English line for a splash key. A key this splash does not know is returned unchanged.
    /// </summary>
    /// <param name="key">A splash status key, such as Splash_InitUI.</param>
    /// <returns>The English sentence, or <paramref name="key"/>.</returns>
    internal static string TextForKey(string key) => key switch
    {
        "Splash_Avalonia" => Text(Avalonia, "en"),
        "Splash_Settings" => Text(Settings, "en"),
        "Splash_Theme" => Text(Theme, "en"),
        "Splash_InitUI" => Text(Interface, "en"),
        "Splash_Media" => Text(Media, "en"),
        "Splash_Hymns" => "Loading hymn files...",
        "Splash_Visualizer" => Text(Visualizer, "en"),
        _ => key
    };

    /// <summary>
    /// Returns the gradient color <paramref name="y"/> pixels down a card of <paramref name="height"/>.
    /// </summary>
    /// <param name="y">The row, from the top of the card.</param>
    /// <param name="height">The card height in pixels.</param>
    /// <returns>The purple at that row.</returns>
    internal static Rgb Gradient(int y, int height)
    {
        if (height < 2)
            return TopColor;

        var t = Math.Clamp(y, 0, height - 1) / (double)(height - 1);
        return new Rgb(Lerp(TopColor.R, BottomColor.R, t), Lerp(TopColor.G, BottomColor.G, t), Lerp(TopColor.B, BottomColor.B, t));
    }

    /// <summary>
    /// Mixes <paramref name="over"/> onto <paramref name="under"/>. <paramref name="amount"/> 0 keeps <paramref name="under"/> and 255 is <paramref name="over"/>.
    /// </summary>
    /// <param name="under">The color behind.</param>
    /// <param name="over">The color in front.</param>
    /// <param name="amount">How much of <paramref name="over"/> to use, from 0 to 255.</param>
    /// <returns>The mixed color.</returns>
    internal static Rgb Mix(Rgb under, Rgb over, int amount)
    {
        if (amount < 0)
            amount = 0;
        if (amount > 255)
            amount = 255;

        return new Rgb(
            (byte)(under.R + (over.R - under.R) * amount / 255),
            (byte)(under.G + (over.G - under.G) * amount / 255),
            (byte)(under.B + (over.B - under.B) * amount / 255));
    }

    /// <summary>
    /// Places the logo, the two lines, and the bar inside a card of <paramref name="width"/> by <paramref name="height"/>.
    /// </summary>
    /// <param name="width">The card width in device pixels.</param>
    /// <param name="height">The card height in device pixels.</param>
    /// <param name="percent">How full the bar is, from 0 to 100.</param>
    /// <returns>The rectangles and font sizes to paint.</returns>
    internal static Frame Place(int width, int height, int percent)
    {
        if (percent < 0)
            percent = 0;
        if (percent > 100)
            percent = 100;

        var logoHeight = Math.Max(1, height * 112 / 300);
        var logoWidth = Math.Max(1, logoHeight * SplashMark.Width / SplashMark.Height);
        var barWidth = Math.Max(1, width * 348 / 450);
        var barHeight = Math.Max(4, height * 6 / 300);
        var fill = barWidth * percent / 100;
        if (percent > 0 && fill < 1)
            fill = 1;

        return new Frame(
            (width - logoWidth) / 2,
            height * 22 / 300,
            logoWidth,
            logoHeight,
            Math.Max(12, height * 28 / 300),
            height * 188 / 300,
            Math.Max(10, height * 15 / 300),
            height * 224 / 300,
            (width - barWidth) / 2,
            height * 252 / 300,
            barWidth,
            barHeight,
            fill);
    }

    private static byte Lerp(byte from, byte to, double t) => (byte)Math.Round(from + (to - from) * t);

    /// <summary>
    /// One painted splash: which step, how full the bar is, and the status line.
    /// </summary>
    /// <param name="Step">The current startup step.</param>
    /// <param name="Percent">How full the bar is, from 1 to 100.</param>
    /// <param name="Status">The sentence under the title.</param>
    internal readonly record struct Snapshot(int Step, int Percent, string Status);

    /// <summary>
    /// Where the logo, title, status, and bar sit on the card.
    /// </summary>
    /// <param name="LogoX">The left of the logo.</param>
    /// <param name="LogoY">The top of the logo.</param>
    /// <param name="LogoWidth">The logo width.</param>
    /// <param name="LogoHeight">The logo height.</param>
    /// <param name="TitleSize">The title height in pixels.</param>
    /// <param name="TitleCenter">The vertical center of the title.</param>
    /// <param name="StatusSize">The status height in pixels.</param>
    /// <param name="StatusCenter">The vertical center of the status line.</param>
    /// <param name="BarX">The left of the track.</param>
    /// <param name="BarY">The top of the track.</param>
    /// <param name="BarWidth">The track width.</param>
    /// <param name="BarHeight">The track height.</param>
    /// <param name="FillWidth">How much of the track is filled.</param>
    internal readonly record struct Frame(
        int LogoX,
        int LogoY,
        int LogoWidth,
        int LogoHeight,
        int TitleSize,
        int TitleCenter,
        int StatusSize,
        int StatusCenter,
        int BarX,
        int BarY,
        int BarWidth,
        int BarHeight,
        int FillWidth);

    /// <summary>
    /// A purple from the splash gradient.
    /// </summary>
    /// <param name="R">Red.</param>
    /// <param name="G">Green.</param>
    /// <param name="B">Blue.</param>
    internal readonly record struct Rgb(byte R, byte G, byte B);
}
