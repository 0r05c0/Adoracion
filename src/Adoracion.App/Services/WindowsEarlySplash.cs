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
using System.Runtime.InteropServices;

namespace Adoracion.App.Services;

/// <summary>
/// Paints the plain splash card with Win32 before Avalonia creates a window.
/// </summary>
internal static partial class WindowsEarlySplash
{
    private const int PerMonitorV2 = -4;
    private const int LogPixelsX = 88;
    private const uint WorkArea = 0x0030;
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsVisible = 0x10000000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTopmost = 0x00000008;
    private const int WsExNoActivate = 0x08000000;
    private const int ShowNoActivate = 4;
    private const uint WmEraseBackground = 0x0014;
    private const uint WmPaint = 0x000F;
    private const int Transparent = 1;
    private const uint DrawCenter = 0x0001;
    private const uint DrawVCenter = 0x0004;
    private const uint DrawSingleLine = 0x0020;
    private const string ClassName = "AdoracionEarlySplash";

    private static readonly WndProc WindowProc = OnMessage;

    private static nint _className;
    private static nint _instance;
    private static nint _hwnd;
    private static nint _background;
    private static int _width;
    private static int _height;
    private static double _scale = 1;

    /// <summary>
    /// Opens the card on the primary work area. Per-monitor DPI is set first so Avalonia keeps it.
    /// </summary>
    internal static void Show()
    {
        if (_hwnd != 0)
            return;

        // Avalonia sets this later. A window created before that call locks the process unaware.
        SetProcessDpiAwarenessContext(PerMonitorV2);
        _scale = EarlySplash.ScaleOf(SystemDpi());
        _width = EarlySplash.Scaled(EarlySplash.CardWidth, _scale);
        _height = EarlySplash.Scaled(EarlySplash.CardHeight, _scale);
        _instance = GetModuleHandleW(null);
        if (!EnsureClass())
            return;

        var origin = Center(_width, _height);
        _hwnd = CreateWindowExW(
            WsExToolWindow | WsExTopmost | WsExNoActivate,
            ClassName,
            EarlySplash.Title,
            WsPopup | WsVisible,
            origin.X,
            origin.Y,
            _width,
            _height,
            0,
            0,
            _instance,
            0);
        if (_hwnd == 0)
            return;

        var radius = EarlySplash.Scaled(EarlySplash.CornerRadius, _scale);
        var region = CreateRoundRectRgn(0, 0, _width + 1, _height + 1, radius * 2, radius * 2);
        if (region != 0)
            SetWindowRgn(_hwnd, region, 1);

        ShowWindow(_hwnd, ShowNoActivate);
        UpdateWindow(_hwnd);
        try
        {
            DwmFlush();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }

    /// <summary>
    /// Destroys the card. Safe when <see cref="Show"/> did not open one.
    /// </summary>
    internal static void Close()
    {
        var hwnd = _hwnd;
        _hwnd = 0;
        if (hwnd != 0)
            DestroyWindow(hwnd);
    }

    private static bool EnsureClass()
    {
        if (_className != 0)
            return true;

        _background = CreateSolidBrush(Rgb(EarlySplash.BackgroundRed, EarlySplash.BackgroundGreen, EarlySplash.BackgroundBlue));
        _className = Marshal.StringToHGlobalUni(ClassName);
        var info = new WndClassW
        {
            Style = 3,
            WndProc = Marshal.GetFunctionPointerForDelegate(WindowProc),
            Instance = _instance,
            Background = _background,
            ClassName = _className
        };
        return RegisterClassW(ref info) != 0;
    }

    private static nint OnMessage(nint hwnd, uint message, nint wParam, nint lParam)
    {
        if (message == WmEraseBackground)
            return 1;

        if (message == WmPaint)
        {
            var paint = new PaintStruct();
            var hdc = BeginPaint(hwnd, ref paint);
            Draw(hdc);
            EndPaint(hwnd, ref paint);
            return 0;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static void Draw(nint hdc)
    {
        var border = EarlySplash.Scaled(EarlySplash.BorderThickness, _scale);
        var primary = CreateSolidBrush(Rgb(EarlySplash.PrimaryRed, EarlySplash.PrimaryGreen, EarlySplash.PrimaryBlue));
        var background = CreateSolidBrush(Rgb(EarlySplash.BackgroundRed, EarlySplash.BackgroundGreen, EarlySplash.BackgroundBlue));
        var track = CreateSolidBrush(Rgb(EarlySplash.TrackRed, EarlySplash.TrackGreen, EarlySplash.TrackBlue));
        var font = CreateFontW(
            -EarlySplash.Scaled(28, _scale),
            0,
            0,
            0,
            700,
            0,
            0,
            0,
            1,
            0,
            0,
            5,
            0,
            "Segoe UI");
        var previous = SelectObject(hdc, font);
        try
        {
            var outer = new Rect(0, 0, _width, _height);
            FillRect(hdc, ref outer, primary);
            var inner = new Rect(border, border, _width - border, _height - border);
            FillRect(hdc, ref inner, background);

            SetBkMode(hdc, Transparent);
            SetTextColor(hdc, Rgb(EarlySplash.PrimaryRed, EarlySplash.PrimaryGreen, EarlySplash.PrimaryBlue));
            var title = new Rect(border, border, _width - border, _height - EarlySplash.Scaled(48, _scale));
            DrawTextW(hdc, EarlySplash.Title, -1, ref title, DrawCenter | DrawVCenter | DrawSingleLine);

            var barWidth = EarlySplash.Scaled(EarlySplash.BarWidth, _scale);
            var barHeight = EarlySplash.Scaled(EarlySplash.BarHeight, _scale);
            var barLeft = (_width - barWidth) / 2;
            var barTop = (int)Math.Round(_height * 0.72);
            var bar = new Rect(barLeft, barTop, barLeft + barWidth, barTop + barHeight);
            FillRect(hdc, ref bar, track);
        }
        finally
        {
            SelectObject(hdc, previous);
            DeleteObject(font);
            DeleteObject(primary);
            DeleteObject(background);
            DeleteObject(track);
        }
    }

    private static int SystemDpi()
    {
        var screen = GetDC(0);
        var dpi = GetDeviceCaps(screen, LogPixelsX);
        ReleaseDC(0, screen);
        return dpi;
    }

    private static Point Center(int width, int height)
    {
        var work = new Rect();
        if (SystemParametersInfoW(WorkArea, 0, ref work, 0) != 0 && work.Right > work.Left && work.Bottom > work.Top)
        {
            return new Point(
                work.Left + (work.Right - work.Left - width) / 2,
                work.Top + (work.Bottom - work.Top - height) / 2);
        }

        return new Point(
            Math.Max(0, (GetSystemMetrics(0) - width) / 2),
            Math.Max(0, (GetSystemMetrics(1) - height) / 2));
    }

    private static int Rgb(byte red, byte green, byte blue) => red | (green << 8) | (blue << 16);

    [LibraryImport("user32")]
    private static partial int SetProcessDpiAwarenessContext(nint value);

    [LibraryImport("user32")]
    private static partial nint GetDC(nint hwnd);

    [LibraryImport("user32")]
    private static partial int ReleaseDC(nint hwnd, nint hdc);

    [LibraryImport("gdi32")]
    private static partial int GetDeviceCaps(nint hdc, int index);

    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SystemParametersInfoW(uint action, uint param, ref Rect rect, uint winIni);

    [LibraryImport("user32")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string? module);

    [LibraryImport("user32")]
    private static partial ushort RegisterClassW(ref WndClassW info);

    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(
        int exStyle,
        string className,
        string windowName,
        int style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint param);

    [LibraryImport("user32")]
    private static partial int DestroyWindow(nint hwnd);

    [LibraryImport("user32")]
    private static partial int ShowWindow(nint hwnd, int command);

    [LibraryImport("user32")]
    private static partial int UpdateWindow(nint hwnd);

    [LibraryImport("gdi32")]
    private static partial nint CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [LibraryImport("user32")]
    private static partial int SetWindowRgn(nint hwnd, nint region, int redraw);

    [LibraryImport("user32")]
    private static partial nint BeginPaint(nint hwnd, ref PaintStruct paint);

    [LibraryImport("user32")]
    private static partial int EndPaint(nint hwnd, ref PaintStruct paint);

    [LibraryImport("user32")]
    private static partial nint DefWindowProcW(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32")]
    private static partial int FillRect(nint hdc, ref Rect rect, nint brush);

    [LibraryImport("gdi32")]
    private static partial nint CreateSolidBrush(int color);

    [LibraryImport("gdi32")]
    private static partial int DeleteObject(nint obj);

    [LibraryImport("gdi32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFontW(
        int height,
        int width,
        int escapement,
        int orientation,
        int weight,
        uint italic,
        uint underline,
        uint strike,
        uint charset,
        uint outPrecision,
        uint clipPrecision,
        uint quality,
        uint pitch,
        string face);

    [LibraryImport("gdi32")]
    private static partial nint SelectObject(nint hdc, nint obj);

    [LibraryImport("gdi32")]
    private static partial int SetBkMode(nint hdc, int mode);

    [LibraryImport("gdi32")]
    private static partial int SetTextColor(nint hdc, int color);

    [LibraryImport("user32", EntryPoint = "DrawTextW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DrawTextW(nint hdc, string text, int length, ref Rect rect, uint format);

    [LibraryImport("dwmapi")]
    private static partial int DwmFlush();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassW
    {
        public uint Style;
        public nint WndProc;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public nint MenuName;
        public nint ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public Rect(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, Size = 72)]
    private struct PaintStruct
    {
        public nint Hdc;
    }

    private readonly struct Point
    {
        public Point(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }

        public int Y { get; }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);
}
