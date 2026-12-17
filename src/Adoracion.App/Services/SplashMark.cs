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
using System.Collections.Generic;
using System.Globalization;

namespace Adoracion.App.Services;

/// <summary>
/// The splash logo, filled from the same <c>AppIcon</c> path the theme uses.
/// Avalonia is not loaded yet, so this rasterizes that geometry itself.
/// </summary>
internal static class SplashMark
{
    /// <summary>
    /// Gets the <c>AppIcon</c> path. It matches <c>Themes/Icons.axaml</c>.
    /// </summary>
    internal const string Geometry =
"""
        M 304.45 61.7527 L 304.45 218.343 L 304.45 374.942 L 276.274 374.942 C 250.249 374.942 246.933
        375.535 232.792 382.7 C 212.54 392.961 193.134 414.221 187.882 431.907 C 183.164 447.794 183.057
        450.466 186.667 463.466 C 191.717 481.651 208.539 496.49 230.321 501.971 C 260.917 509.671
        303.453 494.638 324.534 468.675 C 343.661 445.118 343.759 444.234 343.759 302.061 L 343.759
        176.411 L 352.28 178.071 C 363.814 180.321 379.796 191.869 390.132 205.421 C 410.253 231.801
        411.726 269.776 394.386 314.966 C 391.493 322.502 401.15 318.215 410.587 307.77 C 431.201
        284.953 441.748 246.752 435.999 215.735 C 431.032 188.941 419.437 169.859 387.747 136.319 C
        359.209 106.115 343.763 82.0028 343.759 67.6492 C 343.758 62.0583 342.741 61.7527 324.104
        61.7527 L 304.45 61.7527 z M 5.90313 83.3758 L 5.90313 83.3777 C 5.77689 83.5099 5.64883 83.6409
        5.52423 83.7722 C 6.25887 83.7632 6.99271 83.7504 7.72735 83.7371 C 7.1193 83.6176 6.51358
        83.4961 5.90313 83.3758 z M 665.282 96.6004 C 655.953 96.9517 640.166 99.4589 613.845 104.667 C
        559.764 115.367 507.905 122.698 452.063 127.522 L 414.917 130.725 L 426.841 145.368 C 433.401
        153.421 439.391 161.646 440.157 163.643 C 441.273 166.551 446.297 166.925 465.38 165.53 C
        498.108 163.138 572.917 152.202 620.259 142.887 C 641.88 138.634 660.457 135.147 661.538 135.141
        C 662.619 135.137 663.499 240.095 663.499 368.384 C 663.499 563.509 662.914 601.643 659.927
        601.643 C 657.963 601.643 641.906 598.697 624.245 595.1 C 545.985 579.162 445.49 568.371 351.618
        565.831 C 237.552 562.745 121.094 573.554 -26.4309 600.903 L -33.6359 602.237 L -33.6359 368.684
        C -33.6359 240.232 -33.0008 135.132 -32.216 135.132 C -31.4312 135.132 -9.27587 139.209 17.0164
        144.188 C 99.444 159.799 175.075 168.175 248.03 169.772 C 286.817 170.622 285.362 171.584
        282.292 147.012 L 280.587 133.376 L 225.561 130.182 C 139.206 125.179 78.3996 117.475 3.53595
        102.05 C -34.2653 94.2607 -48.9417 94.7293 -59.0402 104.038 C -73.4601 117.33 -72.9523 107.658
        -72.9523 369.743 C -72.9523 635.916 -73.9077 619.963 -57.1203 634.089 C -46.71 642.849 -37.1989
        642.909 5.67852 634.511 C 111.676 613.749 197.44 605.791 316.245 605.68 C 432.627 605.572
        497.477 611.38 608.423 631.843 C 666.781 642.606 672.994 642.857 684.729 634.958 C 702.442
        623.035 701.431 638.23 702.214 374.108 C 702.684 215.234 702.008 131.401 700.208 124.716 C
        696.462 110.804 685 99.2689 672.608 96.9441 C 670.78 96.6012 668.392 96.4843 665.282 96.6004 z M
        150.71 237.704 C 148.844 237.664 146.719 237.713 144.329 237.85 L 130.161 238.659 L 129.479
        374.942 C 129.105 449.898 129.367 512.695 130.057 514.497 C 131.685 518.748 155.549 518.853
        159.774 514.628 C 163.475 510.927 164.339 246.254 160.669 240.468 C 159.569 238.733 156.306
        237.822 150.71 237.704 z M 515.423 251.762 L 514.743 381.495 C 514.368 452.847 514.646 512.75
        515.362 514.618 C 516.293 517.048 521.705 517.79 534.388 517.235 L 552.112 516.46 L 552.112
        384.112 L 552.112 251.762 L 533.768 251.762 L 515.423 251.762 z M 187.821 267.481 L 187.114
        327.423 L 186.409 387.366 L 195.673 379.239 C 200.765 374.768 208.474 369.275 212.811 367.032 L
        220.698 362.952 L 219.983 315.216 L 219.268 267.481 L 203.55 267.481 L 187.821 267.481 z M
        69.8816 296.311 L 69.1941 379.868 C 68.6881 440.925 69.3278 464.421 71.5789 467.134 C 73.6794
        469.665 78.9012 470.599 87.9949 470.069 L 101.329 469.286 L 101.329 382.803 L 101.329 296.311 L
        85.6102 296.311 L 69.8816 296.311 z M 245.481 296.311 L 244.733 324.848 L 243.983 353.378 L
        253.901 351.733 C 259.357 350.831 267.111 350.089 271.126 350.073 L 278.419 350.038 L 277.679
        323.178 L 276.929 296.311 L 261.2 296.311 L 245.481 296.311 z M 469.376 307.667 C 467.103
        307.702 464.483 307.841 461.481 308.079 L 444.659 309.423 L 443.962 389.036 C 443.469 445.599
        444.135 469.695 446.253 472.247 C 450.728 477.639 481.584 477.186 483.69 471.696 C 484.565
        469.416 485.284 432.937 485.284 390.636 C 485.284 330.094 484.544 312.978 481.798 310.231 C
        479.93 308.363 476.193 307.554 469.376 307.667 z M 583.559 330.386 L 582.845 379.841 C 582.337
        414.955 583.032 430.378 585.229 433.026 C 587.434 435.682 592.922 436.535 604.29 435.987 L
        620.259 435.221 L 620.259 382.803 L 620.259 330.386 L 601.913 330.386 L 583.559 330.386 z M
        26.6414 344.796 C 15.2314 344.796 11.0864 345.825 9.88946 348.944 C 7.81867 354.341 7.81867
        413.882 9.88946 419.278 C 11.0864 422.397 15.2314 423.427 26.6414 423.427 C 38.0514 423.427
        42.1964 422.397 43.3934 419.278 C 44.2683 416.998 44.9871 401.174 44.9871 384.112 C 44.9871
        367.05 44.2683 351.224 43.3934 348.944 C 42.1964 345.825 38.0514 344.796 26.6414 344.796 z M
        400.712 348.403 C 397.456 348.311 393.646 348.603 389.548 349.29 L 376.522 351.468 L 375.807
        399.038 C 375.151 442.774 375.463 446.682 379.733 447.608 C 384.627 448.67 405.667 447.315
        411.241 445.577 C 413.699 444.811 414.52 433.068 414.52 398.557 C 414.52 353.217 414.434 352.514
        408.546 349.831 C 406.666 348.974 403.967 348.496 400.712 348.403 z M 254.048 568.104 C 254.008
        568.122 253.966 568.139 253.927 568.155 C 254.027 568.137 254.126 568.12 254.227 568.104 C
        254.166 568.105 254.109 568.103 254.048 568.104 z M 341.665 623.948 C 324.613 623.948 320.739
        624.685 320.739 627.96 C 320.739 632.839 331.033 653.472 344.696 675.97 C 350.257 685.126
        354.811 693.088 354.811 693.661 C 354.811 694.234 335.353 694.702 311.569 694.702 C 287.785
        694.702 268.319 694.139 268.319 693.446 C 268.319 692.753 272.293 685.975 277.143 678.38 C
        288.893 659.979 302.393 632.953 302.393 627.839 C 302.393 624.39 299.143 623.85 282.37 624.491 L
        262.354 625.257 L 246.333 651.634 C 217.849 698.543 221.942 695.455 175.286 705.325 C 145.892
        711.543 139.182 714.88 133.337 726.184 L 129.282 734.018 L 311.501 734.018 C 411.719 734.018
        493.712 733.373 493.712 732.581 C 493.712 731.789 492.001 727.824 489.907 723.774 C 485.265
        714.798 479.599 712.422 442.059 703.733 C 425.633 699.931 409.75 694.63 406.032 691.706 C
        398.754 685.981 379.621 657.555 369.196 636.981 L 362.585 623.948 L 341.665 623.948 z M 393.618
        628.536 C 394.357 628.695 395.095 628.854 395.831 629.026 L 395.788 628.589 L 393.618 628.536 z
        """;

    private const int Samples = 3;

    private static readonly Edge[] Edges;
    private static readonly float MinX;
    private static readonly float MinY;
    private static readonly float SpanX;
    private static readonly float SpanY;

    /// <summary>Gets the geometry width, used to keep the logo's proportions.</summary>
    internal static int Width { get; }

    /// <summary>Gets the geometry height, used to keep the logo's proportions.</summary>
    internal static int Height { get; }

    static SplashMark()
    {
        Edges = Build(out var minX, out var minY, out var maxX, out var maxY);
        MinX = minX;
        MinY = minY;
        SpanX = Math.Max(1f, maxX - minX);
        SpanY = Math.Max(1f, maxY - minY);
        Width = Math.Max(1, (int)Math.Round(SpanX));
        Height = Math.Max(1, (int)Math.Round(SpanY));
    }

    /// <summary>
    /// Returns how solid the icon is at one pixel of a box <paramref name="destWidth"/> by <paramref name="destHeight"/>.
    /// Zero is outside the path.
    /// </summary>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    /// <param name="destWidth">The box width.</param>
    /// <param name="destHeight">The box height.</param>
    /// <returns>0 is clear and 255 is solid.</returns>
    internal static byte Alpha(int x, int y, int destWidth, int destHeight)
    {
        if (destWidth < 1 || destHeight < 1 || (uint)x >= (uint)destWidth || (uint)y >= (uint)destHeight)
            return 0;

        var hits = 0;
        for (var sy = 0; sy < Samples; sy++)
        {
            var gy = MinY + ((y * Samples) + sy + 0.5f) / (destHeight * Samples) * SpanY;
            for (var sx = 0; sx < Samples; sx++)
            {
                var gx = MinX + ((x * Samples) + sx + 0.5f) / (destWidth * Samples) * SpanX;
                if (Contains(gx, gy))
                    hits++;
            }
        }

        return (byte)(hits * 255 / (Samples * Samples));
    }

    /// <summary>
    /// Paints the white icon over the splash gradient into a top-down BGRA buffer.
    /// </summary>
    /// <param name="bgra">The buffer. Its length is <paramref name="width"/> times <paramref name="height"/> times 4.</param>
    /// <param name="width">The buffer width.</param>
    /// <param name="height">The buffer height.</param>
    /// <param name="cardY">Where this buffer sits on the card, so the gradient matches the rows behind it.</param>
    /// <param name="cardHeight">The card height.</param>
    internal static void Paint(Span<byte> bgra, int width, int height, int cardY, int cardHeight)
    {
        if (width < 1 || height < 1)
            return;

        var cover = new byte[width * height];
        var rows = height * Samples;
        var crossings = new List<float>(64);
        for (var sy = 0; sy < rows; sy++)
        {
            var gy = MinY + (sy + 0.5f) / rows * SpanY;
            crossings.Clear();
            foreach (var edge in Edges)
            {
                if (gy < edge.Y0 || gy >= edge.Y1)
                    continue;

                crossings.Add(edge.X0 + edge.Dx * (gy - edge.Y0));
            }

            if (crossings.Count < 2)
                continue;

            crossings.Sort();
            var destY = sy / Samples;
            var row = destY * width;
            for (var pair = 0; pair + 1 < crossings.Count; pair += 2)
            {
                var start = (int)Math.Floor((crossings[pair] - MinX) / SpanX * width);
                var end = (int)Math.Ceiling((crossings[pair + 1] - MinX) / SpanX * width);
                if (start < 0)
                    start = 0;
                if (end > width)
                    end = width;
                for (var x = start; x < end; x++)
                    cover[row + x]++;
            }
        }

        var full = Samples;
        var stride = width * 4;
        for (var y = 0; y < height; y++)
        {
            var under = SplashStartup.Gradient(cardY + y, cardHeight);
            var row = y * stride;
            var mask = y * width;
            for (var x = 0; x < width; x++)
            {
                var alpha = cover[mask + x] * 255 / full;
                if (alpha > 255)
                    alpha = 255;
                var red = alpha == 0 ? under.R : (byte)(under.R + (255 - under.R) * alpha / 255);
                var green = alpha == 0 ? under.G : (byte)(under.G + (255 - under.G) * alpha / 255);
                var blue = alpha == 0 ? under.B : (byte)(under.B + (255 - under.B) * alpha / 255);
                var pixel = row + (x * 4);
                bgra[pixel] = blue;
                bgra[pixel + 1] = green;
                bgra[pixel + 2] = red;
                bgra[pixel + 3] = 255;
            }
        }
    }

    private static bool Contains(float x, float y)
    {
        var hits = 0;
        foreach (var edge in Edges)
        {
            if (y < edge.Y0 || y >= edge.Y1)
                continue;
            if (edge.X0 + edge.Dx * (y - edge.Y0) <= x)
                hits++;
        }

        return (hits & 1) == 1;
    }

    private static Edge[] Build(out float minX, out float minY, out float maxX, out float maxY)
    {
        var edges = new List<Edge>();
        var tokens = Split(Geometry);
        var index = 0;
        float cx = 0, cy = 0, sx = 0, sy = 0;
        char command = '\0';
        var figure = new List<(float X, float Y)>();
        var left = float.MaxValue;
        var top = float.MaxValue;
        var right = float.MinValue;
        var bottom = float.MinValue;

        void Add(float x, float y)
        {
            figure.Add((x, y));
            if (x < left) left = x;
            if (y < top) top = y;
            if (x > right) right = x;
            if (y > bottom) bottom = y;
        }

        void CloseFigure()
        {
            if (figure.Count >= 2)
            {
                var first = figure[0];
                var last = figure[^1];
                if (first.X != last.X || first.Y != last.Y)
                    figure.Add(first);
                for (var i = 1; i < figure.Count; i++)
                    edges.Add(Edge.From(figure[i - 1].X, figure[i - 1].Y, figure[i].X, figure[i].Y));
            }

            figure.Clear();
        }

        float Take()
        {
            var value = float.Parse(tokens[index], CultureInfo.InvariantCulture);
            index++;
            return value;
        }

        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token.Length == 1 && char.IsLetter(token[0]))
            {
                command = token[0];
                index++;
            }

            if (command is 'Z' or 'z')
            {
                CloseFigure();
                cx = sx;
                cy = sy;
                command = '\0';
                continue;
            }

            if (command is 'M' or 'm')
            {
                CloseFigure();
                var x = Take();
                var y = Take();
                if (command == 'm')
                {
                    x += cx;
                    y += cy;
                }

                cx = sx = x;
                cy = sy = y;
                Add(x, y);
                command = command == 'M' ? 'L' : 'l';
                continue;
            }

            if (command is 'L' or 'l')
            {
                var x = Take();
                var y = Take();
                if (command == 'l')
                {
                    x += cx;
                    y += cy;
                }

                cx = x;
                cy = y;
                Add(x, y);
                continue;
            }

            if (command is 'C' or 'c')
            {
                var x1 = Take();
                var y1 = Take();
                var x2 = Take();
                var y2 = Take();
                var x = Take();
                var y = Take();
                if (command == 'c')
                {
                    x1 += cx;
                    y1 += cy;
                    x2 += cx;
                    y2 += cy;
                    x += cx;
                    y += cy;
                }

                Flatten(cx, cy, x1, y1, x2, y2, x, y, Add);
                cx = x;
                cy = y;
                continue;
            }

            break;
        }

        CloseFigure();
        if (left == float.MaxValue)
        {
            left = top = 0;
            right = bottom = 1;
        }

        minX = left;
        minY = top;
        maxX = right;
        maxY = bottom;
        return edges.ToArray();
    }

    private static void Flatten(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, Action<float, float> add)
    {
        const int steps = 12;
        for (var step = 1; step <= steps; step++)
        {
            var t = step / (float)steps;
            var u = 1f - t;
            var x = u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3;
            var y = u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3;
            add(x, y);
        }
    }

    private static List<string> Split(string geometry)
    {
        var tokens = new List<string>();
        var start = -1;
        for (var i = 0; i < geometry.Length; i++)
        {
            var c = geometry[i];
            if (char.IsLetter(c))
            {
                if (start >= 0)
                    tokens.Add(geometry[start..i]);
                tokens.Add(char.ToString(c));
                start = -1;
                continue;
            }

            if (c is ' ' or '\n' or '\r' or '\t' or ',')
            {
                if (start >= 0)
                    tokens.Add(geometry[start..i]);
                start = -1;
                continue;
            }

            if (start < 0)
                start = i;
        }

        if (start >= 0)
            tokens.Add(geometry[start..]);
        return tokens;
    }

    private readonly struct Edge
    {
        private Edge(float y0, float y1, float x0, float dx)
        {
            Y0 = y0;
            Y1 = y1;
            X0 = x0;
            Dx = dx;
        }

        public float Y0 { get; }
        public float Y1 { get; }
        public float X0 { get; }
        public float Dx { get; }

        public static Edge From(float x0, float y0, float x1, float y1)
        {
            if (y0 == y1)
                return new Edge(y0, y0, x0, 0);
            if (y0 > y1)
                (x0, y0, x1, y1) = (x1, y1, x0, y0);
            return new Edge(y0, y1, x0, (x1 - x0) / (y1 - y0));
        }
    }
}
