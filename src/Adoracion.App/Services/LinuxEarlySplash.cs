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
using System.Runtime.InteropServices;
using System.Threading;

namespace Adoracion.App.Services;

/// <summary>
/// Paints <see cref="SplashStartup"/> with X11 before Avalonia opens its own display.
/// </summary>
internal static partial class LinuxEarlySplash
{
    private const int PropModeReplace = 0;
    private const int XaAtom = 4;
    private const int Expose = 12;
    private const nint ExposureMask = 1 << 15;

    private static readonly XErrorHandler IgnoreXError = static (_, _) => 0;

    private static nint _display;
    private static nint _window;
    private static int _shown;
    private static int _closing;
    private static Thread? _thread;
    private static ManualResetEventSlim? _ready;

    /// <summary>
    /// Gets whether the card's window has been created.
    /// </summary>
    internal static bool IsShown => Volatile.Read(ref _shown) != 0;

    /// <summary>
    /// Opens the card on the default screen. No display, or no X11 library, leaves startup unchanged.
    /// This thread keeps painting <see cref="SplashStartup.Current"/> while the main thread loads.
    /// </summary>
    internal static void Show()
    {
        if (_thread is not null)
            return;

        // Avalonia calls this too. It has to be the first Xlib call in the process.
        XInitThreads();
        XSetErrorHandler(Marshal.GetFunctionPointerForDelegate(IgnoreXError));
        _closing = 0;
        _ready = new ManualResetEventSlim(false);
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "Early splash"
        };
        _thread.Start();
        _ready.Wait(TimeSpan.FromMilliseconds(800));
    }

    /// <summary>
    /// Asks the card thread to close its display. Safe when <see cref="Show"/> did not open one.
    /// </summary>
    internal static void Close()
    {
        Interlocked.Exchange(ref _closing, 1);
        _thread?.Join(TimeSpan.FromMilliseconds(800));
        _thread = null;
        Volatile.Write(ref _shown, 0);
    }

    private static void Run()
    {
        try
        {
            OpenAndAnimate();
        }
        catch (Exception)
        {
            // The themed splash still opens. A broken card must not take the process down.
        }
        finally
        {
            _ready?.Set();
        }
    }

    private static void OpenAndAnimate()
    {
        _display = XOpenDisplay(0);
        if (_display == 0)
            return;

        var screen = XDefaultScreen(_display);
        var scale = ReadScale(_display);
        var width = EarlySplash.Scaled(EarlySplash.CardWidth, scale);
        var height = EarlySplash.Scaled(EarlySplash.CardHeight, scale);
        var x = Math.Max(0, (XDisplayWidth(_display, screen) - width) / 2);
        var y = Math.Max(0, (XDisplayHeight(_display, screen) - height) / 2);
        var colormap = XDefaultColormap(_display, screen);
        var top = SplashStartup.Gradient(0, height);
        var background = (nuint)((top.R << 16) | (top.G << 8) | top.B);
        _window = XCreateSimpleWindow(
            _display,
            XRootWindow(_display, screen),
            x,
            y,
            (uint)width,
            (uint)height,
            0,
            background,
            background);
        if (_window == 0)
        {
            XCloseDisplay(_display);
            _display = 0;
            return;
        }

        // A compositing window manager paints over an override-redirect window, so this one is managed and borderless.
        HideDecorations();
        SetWindowType("SPLASH");
        Round(width, height, EarlySplash.Scaled(EarlySplash.CornerRadius, scale));
        XStoreName(_display, _window, EarlySplash.Title);
        XSelectInput(_display, _window, ExposureMask);
        XMapRaised(_display, _window);
        WaitForExpose();
        Volatile.Write(ref _shown, 1);

        var titleFont = OpenFont(screen, EarlySplash.Scaled(28, scale), bold: true);
        var statusFont = OpenFont(screen, EarlySplash.Scaled(15, scale), bold: false);
        var signaled = false;
        SplashStartup.Snapshot painted = default;
        var hasPaint = false;
        while (Volatile.Read(ref _closing) == 0)
        {
            DrainEvents();
            var state = SplashStartup.Current;
            // A full redraw every frame wipes the logo and the words, so only paint when the step changes.
            if (!hasPaint || state.Step != painted.Step || state.Status != painted.Status)
            {
                Paint(screen, width, height, colormap, titleFont, statusFont);
                painted = state;
                hasPaint = true;
                if (!signaled)
                {
                    XSync(_display, 0);
                    _ready?.Set();
                    signaled = true;
                }
                else
                {
                    XFlush(_display);
                }
            }

            Thread.Sleep(16);
        }

        if (titleFont != 0)
            XftFontClose(_display, titleFont);
        if (statusFont != 0)
            XftFontClose(_display, statusFont);

        var display = _display;
        var window = _window;
        _display = 0;
        _window = 0;
        if (window != 0)
            XDestroyWindow(display, window);
        XCloseDisplay(display);
    }

    private static void HideDecorations()
    {
        var hints = new MotifHints { Flags = 2 };
        var motif = XInternAtom(_display, "_MOTIF_WM_HINTS", 0);
        XChangeProperty(_display, _window, motif, motif, 32, PropModeReplace, in hints, 5);
    }

    private static void SetWindowType(string kind)
    {
        var property = XInternAtom(_display, "_NET_WM_WINDOW_TYPE", 0);
        var value = XInternAtom(_display, "_NET_WM_WINDOW_TYPE_" + kind, 0);
        XChangeProperty(_display, _window, property, XaAtom, 32, PropModeReplace, in value, 1);
        var state = XInternAtom(_display, "_NET_WM_STATE", 0);
        var above = new AtomPair
        {
            First = XInternAtom(_display, "_NET_WM_STATE_ABOVE", 0),
            Second = XInternAtom(_display, "_NET_WM_STATE_SKIP_TASKBAR", 0)
        };
        XChangeProperty(_display, _window, state, XaAtom, 32, PropModeReplace, in above, 2);
    }

    private static void DrainEvents()
    {
        var ev = new XEvent();
        while (XPending(_display) != 0)
            XNextEvent(_display, ref ev);
    }

    private static void WaitForExpose()
    {
        var deadline = Environment.TickCount64 + 300;
        var ev = new XEvent();
        while (Environment.TickCount64 < deadline)
        {
            XSync(_display, 0);
            while (XPending(_display) != 0)
            {
                XNextEvent(_display, ref ev);
                if (ev.Type == Expose)
                    return;
            }

            Thread.Sleep(5);
        }
    }

    private static void Paint(int screen, int width, int height, nint colormap, nint titleFont, nint statusFont)
    {
        var gc = XCreateGC(_display, _window, 0, 0);
        if (gc == 0)
            return;

        try
        {
            for (var row = 0; row < height; row++)
            {
                var color = SplashStartup.Gradient(row, height);
                XSetForeground(_display, gc, Pack(color));
                XFillRectangle(_display, _window, gc, 0, row, (uint)width, 1);
            }

            var state = SplashStartup.Current;
            var place = SplashStartup.Place(width, height, state.Percent);
            PaintLogo(gc, place, height);
            DrawLine(screen, colormap, titleFont, "#ffffff", EarlySplash.Title, width, place.TitleCenter);
            DrawLine(screen, colormap, statusFont, "#d2c8f0", state.Status, width, place.StatusCenter);
            var track = SplashStartup.Mix(SplashStartup.Gradient(place.BarY, height), new SplashStartup.Rgb(255, 255, 255), 100);
            XSetForeground(_display, gc, Pack(track));
            FillRound(gc, place.BarX, place.BarY, place.BarWidth, place.BarHeight, place.BarHeight / 2);
            if (place.FillWidth > 0)
            {
                XSetForeground(_display, gc, Pack(new SplashStartup.Rgb(255, 255, 255)));
                FillRound(gc, place.BarX, place.BarY, place.FillWidth, place.BarHeight, place.BarHeight / 2);
            }
        }
        finally
        {
            XFreeGC(_display, gc);
        }
    }

    private static void PaintLogo(nint gc, SplashStartup.Frame place, int cardHeight)
    {
        if (place.LogoWidth < 1 || place.LogoHeight < 1)
            return;

        var pixels = new byte[place.LogoWidth * place.LogoHeight * 4];
        SplashMark.Paint(pixels, place.LogoWidth, place.LogoHeight, place.LogoY, cardHeight);
        var buffer = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            Marshal.Copy(pixels, 0, buffer, pixels.Length);
            var screen = XDefaultScreen(_display);
            var image = XCreateImage(
                _display,
                XDefaultVisual(_display, screen),
                (uint)XDefaultDepth(_display, screen),
                2,
                0,
                buffer,
                (uint)place.LogoWidth,
                (uint)place.LogoHeight,
                32,
                place.LogoWidth * 4);
            if (image == 0)
                return;

            XPutImage(
                _display,
                _window,
                gc,
                image,
                0,
                0,
                place.LogoX,
                place.LogoY,
                (uint)place.LogoWidth,
                (uint)place.LogoHeight);
            // XDestroyImage is a macro. The pixel buffer is freed below. The small image header is released with the process.
            Marshal.WriteIntPtr(image, 16, 0);
            XFree(image);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static nuint Pack(SplashStartup.Rgb color) => (nuint)((color.R << 16) | (color.G << 8) | color.B);

    private static void FillRound(nint gc, int x, int y, int width, int height, int radius)
    {
        if (radius < 1 || radius * 2 >= width || radius * 2 >= height)
        {
            XFillRectangle(_display, _window, gc, x, y, (uint)width, (uint)height);
            return;
        }

        var diameter = (uint)(radius * 2);
        XFillRectangle(_display, _window, gc, x + radius, y, (uint)(width - (radius * 2)), (uint)height);
        XFillRectangle(_display, _window, gc, x, y + radius, (uint)width, (uint)(height - (radius * 2)));
        XFillArc(_display, _window, gc, x, y, diameter, diameter, 90 * 64, 90 * 64);
        XFillArc(_display, _window, gc, x + width - (radius * 2), y, diameter, diameter, 0, 90 * 64);
        XFillArc(_display, _window, gc, x + width - (radius * 2), y + height - (radius * 2), diameter, diameter, 270 * 64, 90 * 64);
        XFillArc(_display, _window, gc, x, y + height - (radius * 2), diameter, diameter, 180 * 64, 90 * 64);
    }

    private static void DrawLine(int screen, nint colormap, nint font, string colorName, string text, int width, int centerY)
    {
        if (font == 0 || string.IsNullOrEmpty(text))
            return;

        nint draw = 0;
        try
        {
            var visual = XDefaultVisual(_display, screen);
            var color = new XftColor();
            if (XftColorAllocName(_display, visual, colormap, colorName, ref color) == 0)
                return;

            var length = System.Text.Encoding.UTF8.GetByteCount(text);
            var extents = new XGlyphInfo();
            XftTextExtentsUtf8(_display, font, text, length, ref extents);
            draw = XftDrawCreate(_display, _window, visual, colormap);
            if (draw == 0)
            {
                XftColorFree(_display, visual, colormap, ref color);
                return;
            }

            var ascent = Marshal.ReadInt32(font);
            var textX = Math.Max(0, (width - extents.XOff) / 2);
            var textY = centerY + (ascent / 3);
            XftDrawStringUtf8(draw, ref color, font, textX, textY, text, length);
            XftColorFree(_display, visual, colormap, ref color);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
        finally
        {
            if (draw != 0)
                XftDrawDestroy(draw);
        }
    }

    private static nint OpenFont(int screen, int pixelSize, bool bold)
    {
        var weight = bold ? "bold" : "regular";
        string[] names =
        [
            $"Liberation Sans:{weight}:pixelsize={pixelSize}",
            $"DejaVu Sans:{weight}:pixelsize={pixelSize}",
            $"sans:{weight}:pixelsize={pixelSize}"
        ];
        foreach (var name in names)
        {
            var font = XftFontOpenName(_display, screen, name);
            if (font != 0)
                return font;
        }

        return 0;
    }

    private static void Round(int width, int height, int radius)
    {
        if (radius < 1 || radius * 2 >= width || radius * 2 >= height)
            return;

        nint pixmap = 0;
        nint gc = 0;
        try
        {
            pixmap = XCreatePixmap(_display, _window, (uint)width, (uint)height, 1);
            if (pixmap == 0)
                return;

            gc = XCreateGC(_display, pixmap, 0, 0);
            if (gc == 0)
                return;

            XSetForeground(_display, gc, 0);
            XFillRectangle(_display, pixmap, gc, 0, 0, (uint)width, (uint)height);
            XSetForeground(_display, gc, 1);
            var diameter = (uint)(radius * 2);
            XFillRectangle(_display, pixmap, gc, radius, 0, (uint)(width - (radius * 2)), (uint)height);
            XFillRectangle(_display, pixmap, gc, 0, radius, (uint)width, (uint)(height - (radius * 2)));
            XFillArc(_display, pixmap, gc, 0, 0, diameter, diameter, 90 * 64, 90 * 64);
            XFillArc(_display, pixmap, gc, width - (radius * 2), 0, diameter, diameter, 0, 90 * 64);
            XFillArc(_display, pixmap, gc, width - (radius * 2), height - (radius * 2), diameter, diameter, 270 * 64, 90 * 64);
            XFillArc(_display, pixmap, gc, 0, height - (radius * 2), diameter, diameter, 180 * 64, 90 * 64);
            XShapeCombineMask(_display, _window, 0, 0, 0, pixmap, 0);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
        finally
        {
            if (gc != 0)
                XFreeGC(_display, gc);
            if (pixmap != 0)
                XFreePixmap(_display, pixmap);
        }
    }

    private static double ReadScale(nint display)
    {
        var raw = XGetDefault(display, "Xft", "dpi");
        if (raw == 0)
            return 1;

        var text = Marshal.PtrToStringUTF8(raw);
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dpi))
            return 1;

        return EarlySplash.ScaleOf((int)Math.Round(dpi));
    }

    private static nuint Color(nint display, nint colormap, byte red, byte green, byte blue)
    {
        var color = new XColor
        {
            Red = (ushort)(red * 257),
            Green = (ushort)(green * 257),
            Blue = (ushort)(blue * 257),
            Flags = 7
        };
        if (XAllocColor(display, colormap, ref color) == 0)
            return (nuint)((red << 16) | (green << 8) | blue);

        return color.Pixel;
    }

    [LibraryImport("libX11.so.6")]
    private static partial int XInitThreads();

    [LibraryImport("libX11.so.6")]
    private static partial nint XSetErrorHandler(nint handler);

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XDefaultScreen(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XDefaultDepth(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateImage(
        nint display,
        nint visual,
        uint depth,
        int format,
        int offset,
        nint data,
        uint width,
        uint height,
        int bitmapPad,
        int bytesPerLine);

    [LibraryImport("libX11.so.6")]
    private static partial int XPutImage(
        nint display,
        nint drawable,
        nint gc,
        nint image,
        int sourceX,
        int sourceY,
        int destX,
        int destY,
        uint width,
        uint height);

    [LibraryImport("libX11.so.6")]
    private static partial int XFree(nint data);

    [LibraryImport("libX11.so.6")]
    private static partial nint XRootWindow(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial nint XDefaultColormap(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial nint XDefaultVisual(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial int XDisplayWidth(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial int XDisplayHeight(nint display, int screen);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateSimpleWindow(
        nint display,
        nint parent,
        int x,
        int y,
        uint width,
        uint height,
        uint borderWidth,
        nuint border,
        nuint background);

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XInternAtom(nint display, string name, int onlyIfExists);

    [LibraryImport("libX11.so.6")]
    private static partial int XChangeProperty(
        nint display,
        nint window,
        nint property,
        nint type,
        int format,
        int mode,
        in MotifHints data,
        int count);

    [LibraryImport("libX11.so.6")]
    private static partial int XChangeProperty(
        nint display,
        nint window,
        nint property,
        nint type,
        int format,
        int mode,
        in nint data,
        int count);

    [LibraryImport("libX11.so.6")]
    private static partial int XChangeProperty(
        nint display,
        nint window,
        nint property,
        nint type,
        int format,
        int mode,
        in AtomPair data,
        int count);

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int XStoreName(nint display, nint window, string name);

    [LibraryImport("libX11.so.6")]
    private static partial int XSelectInput(nint display, nint window, nint mask);

    [LibraryImport("libX11.so.6")]
    private static partial int XMapRaised(nint display, nint window);

    [LibraryImport("libX11.so.6")]
    private static partial int XSync(nint display, int discard);

    [LibraryImport("libX11.so.6")]
    private static partial int XFlush(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XPending(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XNextEvent(nint display, ref XEvent ev);

    [LibraryImport("libX11.so.6")]
    private static partial int XDestroyWindow(nint display, nint window);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateGC(nint display, nint drawable, nuint mask, nint values);

    [LibraryImport("libX11.so.6")]
    private static partial int XFreeGC(nint display, nint gc);

    [LibraryImport("libX11.so.6")]
    private static partial int XSetForeground(nint display, nint gc, nuint pixel);

    [LibraryImport("libX11.so.6")]
    private static partial int XFillRectangle(nint display, nint drawable, nint gc, int x, int y, uint width, uint height);

    [LibraryImport("libX11.so.6")]
    private static partial int XFillArc(nint display, nint drawable, nint gc, int x, int y, uint width, uint height, int angle1, int angle2);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreatePixmap(nint display, nint drawable, uint width, uint height, uint depth);

    [LibraryImport("libX11.so.6")]
    private static partial int XFreePixmap(nint display, nint pixmap);

    [LibraryImport("libX11.so.6")]
    private static partial int XAllocColor(nint display, nint colormap, ref XColor color);

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XGetDefault(nint display, string program, string option);

    [LibraryImport("libXext.so.6")]
    private static partial void XShapeCombineMask(nint display, nint window, int kind, int x, int y, nint pixmap, int operation);

    [LibraryImport("libXft.so.2", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XftFontOpenName(nint display, int screen, string name);

    [LibraryImport("libXft.so.2")]
    private static partial void XftFontClose(nint display, nint font);

    [LibraryImport("libXft.so.2")]
    private static partial nint XftDrawCreate(nint display, nint drawable, nint visual, nint colormap);

    [LibraryImport("libXft.so.2")]
    private static partial void XftDrawDestroy(nint draw);

    [LibraryImport("libXft.so.2", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int XftColorAllocName(nint display, nint visual, nint colormap, string name, ref XftColor color);

    [LibraryImport("libXft.so.2")]
    private static partial void XftColorFree(nint display, nint visual, nint colormap, ref XftColor color);

    [LibraryImport("libXft.so.2", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void XftTextExtentsUtf8(nint display, nint font, string text, int length, ref XGlyphInfo extents);

    [LibraryImport("libXft.so.2", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void XftDrawStringUtf8(nint draw, ref XftColor color, nint font, int x, int y, string text, int length);

    [StructLayout(LayoutKind.Sequential)]
    private struct MotifHints
    {
        public nuint Flags;
        public nuint Functions;
        public nuint Decorations;
        public nint InputMode;
        public nuint Status;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AtomPair
    {
        public nint First;
        public nint Second;
    }

    [StructLayout(LayoutKind.Sequential, Size = 192)]
    private struct XEvent
    {
        public int Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XColor
    {
        public nuint Pixel;
        public ushort Red;
        public ushort Green;
        public ushort Blue;
        public byte Flags;
        public byte Pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XftColor
    {
        public nuint Pixel;
        public ushort Red;
        public ushort Green;
        public ushort Blue;
        public ushort Alpha;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XGlyphInfo
    {
        public ushort Width;
        public ushort Height;
        public short X;
        public short Y;
        public short XOff;
        public short YOff;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int XErrorHandler(nint display, nint error);
}
