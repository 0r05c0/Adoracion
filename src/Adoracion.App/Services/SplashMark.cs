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

namespace Adoracion.App.Services;

/// <summary>
/// The white monitor mark painted on the splash. It does not depend on a theme or on Avalonia.
/// </summary>
internal static class SplashMark
{
    /// <summary>Gets the mark width in source pixels.</summary>
    internal const int Width = 81;

    /// <summary>Gets the mark height in source pixels.</summary>
    internal const int Height = 70;

    private static readonly byte[] Pixels = Convert.FromBase64String("""
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAX4qKbwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvf//+lcAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv////6UAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv////+g6AAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACOX0NrMpHVGJBMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv/////+vDAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAADBkzXoy10+PATAAAFMD/////////+NOqgV5ELhYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv///////
        ggAAAAAAAAAAAAAAAAAAAAAADCQ+V3mdxOf/////////6joATP/////////////////34Mi0n4RtV0IrEwAAAAAAAAAAAAAAAAAA
        v///////82QAAAAAAAAAAAAfOU9nf5Wov9jy/////////////////7UAav/////6////////////////////9+3l29fPxLCfinxp
        Wkw5GQAAv////////+dMAAAAdaC3zNji6/P9///////////////////7+v///+Mmff///4U2ZpfC2OXy/f//////////////////
        //////////36qAAAv//////////XNgAAjP3/////////////////////8OLPrHxJP8///+cxif///2wAAAAAACxMaoylvdLo////
        ////////////////////yhYAv///////////xyMAD7f/////////////8trErZJsRh8AAAAADsf//+0+lf///2wAAAAAAAAAAAAA
        AB82TGeEpLrK2Or3////////////zBsAv////////////7QAADTY///t17+kh2pSPiYPAAAAAAAAAAAADsf//+1Bnf///WoAAAAA
        AAAAAAAAAAAAAAAAAAAOFBsfJzRHV2x8jIyFTAAAv/////////////+JAAAXJiQbEwAAAAAAAAAAAAAAAAAAAAAADMX//+1Bnf//
        91wAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv////4+a3f/////ySQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALj/
        /+1Bnf//91cAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv///+jYAKaj/////ugAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAALD//+1Bnf//91cAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAv///+jQAAA+i////8EQAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAALD//+1BqP//9VYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAyP//+jQAAAAXvP///3kAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAALj//+1BpP//91cAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAwP//+jQAAAAAUvf//6wA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAALL//+1BsP//9VQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAxP//+jQAAAAA
        AL3//7cAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALX//+1BsP//9VQAAAAAAAAAAAAAAAAAAAAAOmleEwAAAAAAAAAAAAAAAAAAxf//
        +jQAAAAAAJn//70AAAAAAAAAAAAAAAAAAAAAAAAAAAAAALX//+1BsP//91cAAAAAAAAAAAAAAAAAAAAApf3vZgAAAAAAAAAAAAAA
        AAAAv///+jQAAAAAAHH//7AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAAAAAAAAAAtf//gQAAAAAA
        AAAAAAAAAAAAv///+jQAAAAAAF74/5UAAAAAAAAAK8zy8pIAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAAAAAAAAAAtf//
        ggAARFpaEwAAAAAAAAAAv///+jQAAAAAAHH/+mQAAAAAAAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAAAAAA
        AAAAtf//ggAA2v//WQAAAAAAAAAAv///+jQAAAAAAH//3RsAAAAAAAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAA
        AAAAAAAAAAAAtf//jQAA2v//XAAAAAAAAAAAv///+jQAAAAAAJ//nAAAAAAAAAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//91cA
        AAAAAAAAAAAATllXAAAAtf//lwAA2v//bQAAPFlSGQAAv///+jQAAAAAF8rXJAAAAAAAAAAAL+L//6cAAAAAAAAAAAAAALD//+1B
        sP//91cAAAAAAAAAAAAA7f//JAAAtf//lwAA2v//dAARwv/4aQAAv///+jQAAAAARNpXAAAAKTc5AAAAL+L//6cAAAAAAAAAAAAA
        ALD//+1BsP//91cAAAAAAAAAAAAA8v//JgAAtf//lwAA2v//dAARxf//bQAAv///+jQAAAAAP18AAABS0urteQAAL+L//6cAAAAA
        AAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAA8v//JgAAtf//lwAA2v//dAAXzP//egAAv///+jQAAAAAAAAAAABs////qgAAL+L/
        /6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAA8///JgAAtf//lwAA2v//dAAf0v//ggAAv///+jQAAAAAAAAAAABs////
        sAAAL+L//6cAAA+w2tqgAAAAALD//+1BsP//91cAAAAAPEw+AAAX9///JgAAtf//lwAA2v//dAAf0P/rcgAAv///+jQAAAAAFxMA
        AABs////sAAAL+L//6cAABbb///NAAAAALD//+1BsP//91cAAAA85f/lRAAb9///JgAAtf//lwAA3///cgAARkw8EwAAv///+jQA
        ADqszMI2AABs////sAAAL+L//6cAABnl///NAAAAALD//+1BsP//91cAAABM///7ZwAb9///JgAAtf//lwAA7//iSQAAAAAAAAAA
        wP//+jQAAGb///9tAABs////sAAAL+L//6cAABzw///NAAAAALD//+1BsP//91cAAABM////bAAb9///JgAAuv//lwAA6LIsAAAA
        HjE/Pz9R2P//+jQAAGb///90AABs////sAAAL+L//6cAAB7y///NAAAAALD//+1BsP//91cAAABM////bAAb9///JgARxf//lwAA
        dQAAAEes8v//////////+jQAAGb///90AABs////sAAAL+L//6cAAB7y///NAAAAALD//+1BsP//91cAAABM////bAAb9///JgAR
        xf//lwAAAAAOj/L/////////////+jQAAGf///90AABs////sAAAL+L//6cAAB7y///NAAAAALD//+1BsP//91cAAABM///9agAb
        9///JgARxf//lwAAAA6g////////////////+jMAAHr///90AABs////sAAAL+L//6cAAB7y///NAAAAALD//+1BsP//91cAAABJ
        +//1VwAb9///JgARxf//lwAAAJT/////////////////+CcAAIH///90AABs////sAAAL+L//6cAABzw///NAAAAALD//+1BsP//
        91cAAAAZjaeRHgAb9///JgARxf//lQAATPv/////////////////9RQAAIH///90AABs////sAAAL+L//6cAABnl///NAAAAALD/
        /+1BsP//91cAAAAAAAAAAAAb9///JgARxf//iQAAtP//////////////////6AAAAH////9sAABs////sAAAL+L//6cAAACd29un
        AAAAALD//+1BsP//91cAAAAAAAAAAAAX9///JgARxf//ggAT7///////////////////ugAAAGHv+/JMAABs////sAAAL+L//6cA
        AAAAFBYMAAAAALD//+1BsP//91cAAAAAAAAAAAAA8///JgARxf//ggAs+P//////////////////agAAAABHQSQAAABs/f//sAAA
        L+L//6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAA6P//JgARxf//ggAT6v////////////////+9EQAAAAAAAAAAAABh
        +v//rAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAAUXFtAAARxf//ggAAov///////////////9M0AAAAAAAA
        AAAAAAA0z//zfAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//808AAAAAAAAAAAAAAAAAAAARxP//dQAAM8z/////////////sjYA
        AAAAAAAAAAAAAAAAFiMeAAAAM+f//6cAAAAAAAAAAAAAALD//+s6sP//91YAAAAAAAAAAAAAAAAAAAARxf//dAAAAD/K////////
        /+WPGQAAAAAAAAAAAAAAAAAAAAAAAAAAL+P//6cAAAAAAAAAAAAAALD//+0/sP//91cAAAAAAAAAAAAAAAAAAAAOwP//bAAAAAAZ
        dbTI0sqqfywAAAAAAAAAAAAAAAAAAAAAAAAAAAAAL+L//6cAAAAAAAAAAAAAALD//+1BsP//91cAAAAAAAAAAAAAAAAAAAAAtP/z
        XAAAAAAAAAAWHhYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALN3//6QAAAAAAAAAAAAAALD//+1Brf//91cAAAAAAAAAAAAAAAAA
        AAAALmlPAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAD5ZWTEAAAAAAAAAAAAAALD//+1Bov//9VQAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALT//+0+qv//8kwA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALz//+gx
        ov//9VIAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        ALX//+gznf//91cAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAALD//+cunf//91cAAAAAAAAAAAAAAAAAAAAAAAAAAAARFhshJzZHV2lydHR0dHR0dHR0cV5WRz8sJB4XDgAAAAAAAAAA
        AAAAAAAAAAAAAAAAALD//+csnP//91cAAAAAAAAAAAAAAAAWJzdKXHSMpL/Q3ev7//////////////////////////////Lgyrqo
        kn9pUj8uHAAAAAAAAAAAAAAAALf//+csjf//91cAAAAAAAAbPmGHorjK2+v9////////////////////////////////////////
        //////////////Liz72oj2xEHgAAAAAADMX//+Ihhf//+GkALlqCr8/g7fr/////////////////////////////////////////
        //////////////////////////////3v4M+sf0wXK93//90WdP////Lv+P/////////////////////17+jj3djSyre0rJ2ampqa
        mpqampqamqWytMTN09fb4Oft9/////////////////////3z5////9gAV////////////////////eXTwrCfim9UQjQnFgAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAATHC5CWnWPpLXI3/f//////////////////8gAIdD///////////3btY9qSjEfDwAAAAAAAAAA
        AAAAAAAAABtpgYJkAABtlZeRKwAAAAAAAAAAAAAAAAAAAAAWLERefaTF6v///////////4UAADe68/jz16p3TCYUAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAKL7//+nAA69////nwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAOHDRch7fg8/fgfQAAAAAAISYOAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAWvL///9PAAB5////90IAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADxsAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAUxf///7gAAAAc2P///7oAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB3////8k8AAAAAbP////9tAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADPn////oAAAAAAAALz////fNAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAFrj////bLAAAAAAAAETz////shMAAAAAAAAAAAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA8rP/////PUkxMTExMTGTY/////6Q8AAAAAAAAAAAA
        AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACZWhbXr///////////////////////////quIpS
        IQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACN9x+X3////////////////////////////
        ///////z4MSEJAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANNX/////////////////////////
        ////////////////////2i8AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAXrC1tbW1tbW1tbW1tbW1
        tbW1tbW1tbW1tbW1tbW1tbSsp6enpEcAAAAAAAAAAAAAAAAAAAAAAAAAAAAA
        """);

    /// <summary>
    /// Returns the mark's alpha at one pixel of a box <paramref name="destWidth"/> by <paramref name="destHeight"/>.
    /// Zero is clear.
    /// </summary>
    /// <param name="x">The pixel column in the destination box.</param>
    /// <param name="y">The pixel row in the destination box.</param>
    /// <param name="destWidth">The box width.</param>
    /// <param name="destHeight">The box height.</param>
    /// <returns>0 is clear and 255 is solid white.</returns>
    internal static byte Alpha(int x, int y, int destWidth, int destHeight)
    {
        if (destWidth < 1 || destHeight < 1 || (uint)x >= (uint)destWidth || (uint)y >= (uint)destHeight)
            return 0;

        var sx = (x + 0.5) * Width / destWidth - 0.5;
        var sy = (y + 0.5) * Height / destHeight - 0.5;
        var x0 = (int)Math.Floor(sx);
        var y0 = (int)Math.Floor(sy);
        var fx = sx - x0;
        var fy = sy - y0;
        var value = At(x0, y0) * (1 - fx) * (1 - fy)
            + At(x0 + 1, y0) * fx * (1 - fy)
            + At(x0, y0 + 1) * (1 - fx) * fy
            + At(x0 + 1, y0 + 1) * fx * fy;
        var alpha = (int)Math.Round(value);
        if (alpha < 0)
            return 0;
        return alpha > 255 ? (byte)255 : (byte)alpha;
    }

    /// <summary>
    /// Paints the white mark over the splash gradient into a top-down BGRA buffer.
    /// </summary>
    /// <param name="bgra">The buffer. Its length is <paramref name="width"/> times <paramref name="height"/> times 4.</param>
    /// <param name="width">The buffer width.</param>
    /// <param name="height">The buffer height.</param>
    /// <param name="cardY">Where this buffer sits on the card, so the gradient matches the rows behind it.</param>
    /// <param name="cardHeight">The card height.</param>
    internal static void Paint(Span<byte> bgra, int width, int height, int cardY, int cardHeight)
    {
        var stride = width * 4;
        for (var y = 0; y < height; y++)
        {
            var under = SplashStartup.Gradient(cardY + y, cardHeight);
            var row = y * stride;
            for (var x = 0; x < width; x++)
            {
                var alpha = Alpha(x, y, width, height);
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

    private static int At(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height)
            return 0;

        return Pixels[(y * Width) + x];
    }
}
