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
using System.Threading;

namespace Adoracion.App.Services;

/// <summary>
/// Paints <see cref="SplashStartup"/> with Win32 before Avalonia creates a window.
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
    private const uint WmDestroy = 0x0002;
    private const uint WmClose = 0x0010;
    private const uint WmEraseBackground = 0x0014;
    private const uint WmPaint = 0x000F;
    private const uint WmTimer = 0x0113;
    private const int Transparent = 1;
    private const uint DrawCenter = 0x0001;
    private const uint DrawVCenter = 0x0004;
    private const uint DrawSingleLine = 0x0020;
    private const string ClassName = "AdoracionEarlySplash";
    private const uint GradientVertical = 1;

    private static readonly WndProc WindowProc = OnMessage;

    private static nint _className;
    private static nint _instance;
    private static nint _hwnd;
    private static nint _background;
    private static int _width;
    private static int _height;
    private static int _shown;
    private static int _closing;
    private static int _paintedStep = -1;
    private static string? _paintedStatus;
    private static double _scale = 1;
    private static Thread? _thread;
    private static ManualResetEventSlim? _ready;

    /// <summary>
    /// Gets whether the card's window has been created.
    /// </summary>
    internal static bool IsShown => Volatile.Read(ref _shown) != 0;

    /// <summary>
    /// Opens the card on the primary work area. Per-monitor DPI is set first so Avalonia keeps it.
    /// This window's thread keeps painting <see cref="SplashStartup.Current"/> while the main thread loads.
    /// </summary>
    internal static void Show()
    {
        if (_thread is not null)
            return;

        // Avalonia sets this later. A window created before that call locks the process unaware.
        SetProcessDpiAwarenessContext(PerMonitorV2);
        _closing = 0;
        _ready = new ManualResetEventSlim(false);
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "Early splash"
        };
        if (OperatingSystem.IsWindows())
            _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait(TimeSpan.FromMilliseconds(800));
    }

    /// <summary>
    /// Destroys the card. Safe when <see cref="Show"/> did not open one.
    /// </summary>
    internal static void Close()
    {
        Interlocked.Exchange(ref _closing, 1);
        var thread = _thread;
        if (thread is null)
            return;

        var deadline = Environment.TickCount64 + 800;
        while (Environment.TickCount64 < deadline && thread.IsAlive)
        {
            var hwnd = _hwnd;
            if (hwnd != 0)
            {
                PostMessageW(hwnd, WmClose, 0, 0);
                break;
            }

            Thread.Sleep(5);
        }

        thread.Join(TimeSpan.FromMilliseconds(400));
        _thread = null;
        Volatile.Write(ref _shown, 0);
    }

    private static void Run()
    {
        try
        {
            if (Volatile.Read(ref _closing) != 0)
                return;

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
            if (_hwnd == 0 || Volatile.Read(ref _closing) != 0)
            {
                if (_hwnd != 0)
                    DestroyWindow(_hwnd);
                return;
            }

            Volatile.Write(ref _shown, 1);

            var radius = EarlySplash.Scaled(EarlySplash.CornerRadius, _scale);
            var region = CreateRoundRectRgn(0, 0, _width + 1, _height + 1, radius * 2, radius * 2);
            if (region != 0)
                SetWindowRgn(_hwnd, region, 1);

            ShowWindow(_hwnd, ShowNoActivate);
            SetTimer(_hwnd, 1, 16, 0);
            UpdateWindow(_hwnd);
            try
            {
                DwmFlush();
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
            }

            _ready?.Set();
            var message = new Msg();
            while (GetMessageW(ref message, 0, 0, 0) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessageW(ref message);
            }
        }
        catch (Exception)
        {
            // The themed splash still opens. A broken card must not take the process down.
        }
        finally
        {
            _hwnd = 0;
            _ready?.Set();
        }
    }

    private static bool EnsureClass()
    {
        if (_className != 0)
            return true;

        var top = SplashStartup.Gradient(0, 1);
        _background = CreateSolidBrush(Rgb(top.R, top.G, top.B));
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

        if (message == WmTimer)
        {
            var state = SplashStartup.Current;
            if (state.Step != _paintedStep || state.Status != _paintedStatus)
                InvalidateRect(hwnd, 0, 0);

            return 0;
        }

        if (message == WmClose)
        {
            KillTimer(hwnd, 1);
            DestroyWindow(hwnd);
            return 0;
        }

        if (message == WmDestroy)
        {
            PostQuitMessage(0);
            return 0;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static void Draw(nint hdc)
    {
        var state = SplashStartup.Current;
        _paintedStep = state.Step;
        _paintedStatus = state.Status;
        var place = SplashStartup.Place(_width, _height, state.Percent);
        FillGradient(hdc);
        PaintLogo(hdc, place);
        var titleFont = CreateFontW(-place.TitleSize, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        var statusFont = CreateFontW(-place.StatusSize, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        var white = CreateSolidBrush(Rgb(255, 255, 255));
        var trackColor = SplashStartup.Mix(SplashStartup.Gradient(place.BarY, _height), new SplashStartup.Rgb(255, 255, 255), 100);
        var track = CreateSolidBrush(Rgb(trackColor.R, trackColor.G, trackColor.B));
        var previous = SelectObject(hdc, titleFont);
        try
        {
            SetBkMode(hdc, Transparent);
            SetTextColor(hdc, Rgb(255, 255, 255));
            DrawCentered(hdc, EarlySplash.Title, place.TitleCenter, place.TitleSize);
            SelectObject(hdc, statusFont);
            SetTextColor(hdc, Rgb(210, 204, 240));
            DrawCentered(hdc, state.Status, place.StatusCenter, place.StatusSize);
            FillPill(hdc, place.BarX, place.BarY, place.BarWidth, place.BarHeight, track);
            if (place.FillWidth > 0)
                FillPill(hdc, place.BarX, place.BarY, place.FillWidth, place.BarHeight, white);
        }
        finally
        {
            SelectObject(hdc, previous);
            DeleteObject(titleFont);
            DeleteObject(statusFont);
            DeleteObject(white);
            DeleteObject(track);
        }
    }

    private static void FillGradient(nint hdc)
    {
        var top = SplashStartup.Gradient(0, _height);
        var bottom = SplashStartup.Gradient(_height - 1, _height);
        var vertices = new[]
        {
            new TriVertex { X = 0, Y = 0, Red = Spread(top.R), Green = Spread(top.G), Blue = Spread(top.B) },
            new TriVertex { X = _width, Y = _height, Red = Spread(bottom.R), Green = Spread(bottom.G), Blue = Spread(bottom.B) }
        };
        var mesh = new[] { new GradientMesh { Upper = 0, Lower = 1 } };
        if (GradientFill(hdc, vertices, 2, mesh, 1, GradientVertical) != 0)
            return;

        var brush = CreateSolidBrush(Rgb(top.R, top.G, top.B));
        var rect = new Rect(0, 0, _width, _height);
        FillRect(hdc, ref rect, brush);
        DeleteObject(brush);
    }

    private static void PaintLogo(nint hdc, SplashStartup.Frame place)
    {
        if (place.LogoWidth < 1 || place.LogoHeight < 1)
            return;

        var pixels = new byte[place.LogoWidth * place.LogoHeight * 4];
        SplashMark.Paint(pixels, place.LogoWidth, place.LogoHeight, place.LogoY, _height);
        var info = new BitmapInfo
        {
            Size = 40,
            Width = place.LogoWidth,
            Height = -place.LogoHeight,
            Planes = 1,
            BitCount = 32
        };
        SetDIBitsToDevice(
            hdc,
            place.LogoX,
            place.LogoY,
            (uint)place.LogoWidth,
            (uint)place.LogoHeight,
            0,
            0,
            0,
            (uint)place.LogoHeight,
            pixels,
            ref info,
            0);
    }

    private static void DrawCentered(nint hdc, string text, int centerY, int size)
    {
        var band = Math.Max(size, 1);
        var rect = new Rect(0, centerY - (band / 2), _width, centerY + (band / 2) + 2);
        DrawTextW(hdc, text, -1, ref rect, DrawCenter | DrawVCenter | DrawSingleLine);
    }

    private static void FillPill(nint hdc, int x, int y, int width, int height, nint brush)
    {
        if (width < 1 || height < 1)
            return;

        var region = CreateRoundRectRgn(x, y, x + width + 1, y + height + 1, height, height);
        if (region != 0)
            SelectClipRgn(hdc, region);
        var rect = new Rect(x, y, x + width, y + height);
        FillRect(hdc, ref rect, brush);
        SelectClipRgn(hdc, 0);
        if (region != 0)
            DeleteObject(region);
    }

    private static ushort Spread(byte channel) => (ushort)(channel * 257);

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
    private static partial int PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32")]
    private static partial int GetMessageW(ref Msg message, nint hwnd, uint filterMin, uint filterMax);

    [LibraryImport("user32")]
    private static partial int TranslateMessage(ref Msg message);

    [LibraryImport("user32")]
    private static partial nint DispatchMessageW(ref Msg message);

    [LibraryImport("user32")]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32")]
    private static partial nuint SetTimer(nint hwnd, nuint id, uint milliseconds, nint procedure);

    [LibraryImport("user32")]
    private static partial int KillTimer(nint hwnd, nuint id);

    [LibraryImport("user32")]
    private static partial int InvalidateRect(nint hwnd, nint rect, int erase);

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
    private static partial int SelectClipRgn(nint hdc, nint region);

    [LibraryImport("msimg32")]
    private static partial int GradientFill(
        nint hdc,
        TriVertex[] vertices,
        uint vertexCount,
        GradientMesh[] meshes,
        uint meshCount,
        uint mode);

    [LibraryImport("gdi32")]
    private static partial int SetDIBitsToDevice(
        nint hdc,
        int xDest,
        int yDest,
        uint width,
        uint height,
        int xSrc,
        int ySrc,
        uint startScan,
        uint scanLines,
        byte[] bits,
        ref BitmapInfo info,
        uint colorUse);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct TriVertex
    {
        public int X;
        public int Y;
        public ushort Red;
        public ushort Green;
        public ushort Blue;
        public ushort Alpha;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GradientMesh
    {
        public uint Upper;
        public uint Lower;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Hwnd;
        public uint Message;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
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
