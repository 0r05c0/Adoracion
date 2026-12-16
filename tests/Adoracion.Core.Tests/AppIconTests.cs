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

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the Windows application icon sizes, colors, centering, and corner radius.
/// </summary>
public class AppIconTests
{
    // Windows 11 target sizes for the tray, taskbar, and Start pins.
    private static readonly int[] WindowsSizes =
    {
        16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256
    };

    private const byte BackgroundRed = 81;
    private const byte BackgroundGreen = 51;
    private const byte BackgroundBlue = 171;

    // Corner radius as a fraction of the icon width.
    private const double CornerRadiusFraction = 0.2237;

    private static readonly string[] WindowFiles =
    {
        "MainWindow.axaml",
        "SplashWindow.axaml",
        "SettingsWindow.axaml",
        "MediaWindow.axaml",
        "DialogWindow.axaml",
        "PlaylistFileWindow.axaml"
    };

    /// <summary>
    /// The icon carries every Windows 11 size, keeps the v1 purple and white, centers the mark, and rounds the plate.
    /// </summary>
    [Fact]
    public void Icon_matches_windows_11_sizes_and_centers_the_logo()
    {
        var root = FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Adoracion.App.csproj"));
        var installer = File.ReadAllText(Path.Combine(root, "packaging", "installer_script.iss"));
        var iconPath = Path.Combine(root, "src", "Adoracion.App", "adoracion-icon.ico");

        Assert.Contains("<ApplicationIcon>adoracion-icon.ico</ApplicationIcon>", project, StringComparison.Ordinal);
        Assert.Contains("adoracion-icon.ico", project, StringComparison.Ordinal);
        Assert.Contains("SetupIconFile=..\\src\\Adoracion.App\\adoracion-icon.ico", installer, StringComparison.Ordinal);

        foreach (var window in WindowFiles)
        {
            var axaml = File.ReadAllText(Path.Combine(root, "src", "Adoracion.App", "Views", window));
            Assert.Contains("Icon=\"avares://Adoracion.App/adoracion-icon.ico\"", axaml, StringComparison.Ordinal);
        }

        var images = ReadIcon(File.ReadAllBytes(iconPath));
        Assert.Equal(WindowsSizes, images.Select(image => image.Size).ToArray());

        foreach (var image in images)
        {
            Assert.True(image.Pixel(0, 0).Alpha <= 16, $"The {image.Size}px top-left corner is filled in.");
            Assert.True(image.Pixel(image.Size - 1, 0).Alpha <= 16, $"The {image.Size}px top-right corner is filled in.");
            Assert.True(image.Pixel(0, image.Size - 1).Alpha <= 16, $"The {image.Size}px bottom-left corner is filled in.");
            Assert.True(image.Pixel(image.Size - 1, image.Size - 1).Alpha <= 16, $"The {image.Size}px bottom-right corner is filled in.");

            var plate = image.Pixel(image.Size / 2, 1);
            Assert.Equal(BackgroundRed, plate.Red);
            Assert.Equal(BackgroundGreen, plate.Green);
            Assert.Equal(BackgroundBlue, plate.Blue);
            Assert.Equal(255, plate.Alpha);
            AssertRoundedCorner(image);

            var (left, right, top, bottom, hasWhite) = InkPadding(image);
            Assert.Equal(left, right);
            Assert.Equal(top, bottom);
            Assert.True(top >= left, $"The {image.Size}px vertical margin {top} is smaller than the side margin {left}.");
            Assert.True(left >= Math.Max(1, image.Size / 16), $"The {image.Size}px icon leaves only {left}px beside the logo.");
            Assert.True(hasWhite, $"The {image.Size}px icon has no white logo.");
        }
    }

    private static (int Left, int Right, int Top, int Bottom, bool HasWhite) InkPadding(IconImage image)
    {
        var minX = image.Size;
        var minY = image.Size;
        var maxX = -1;
        var maxY = -1;
        var hasWhite = false;
        for (var y = 0; y < image.Size; y++)
        {
            for (var x = 0; x < image.Size; x++)
            {
                var pixel = image.Pixel(x, y);
                if (pixel.Alpha < 32)
                    continue;

                if (pixel.Red > 240 && pixel.Green > 240 && pixel.Blue > 240)
                    hasWhite = true;

                var distance = Math.Abs(pixel.Red - BackgroundRed)
                    + Math.Abs(pixel.Green - BackgroundGreen)
                    + Math.Abs(pixel.Blue - BackgroundBlue);
                if (distance <= 24)
                    continue;

                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        return (minX, image.Size - 1 - maxX, minY, image.Size - 1 - maxY, hasWhite);
    }

    private static void AssertRoundedCorner(IconImage image)
    {
        var radius = image.Size * CornerRadiusFraction;
        var expected = radius * (1 - 1 / Math.Sqrt(2));
        var firstOpaque = -1;
        for (var step = 0; step < image.Size; step++)
        {
            if (image.Pixel(step, step).Alpha > 128)
            {
                firstOpaque = step;
                break;
            }
        }

        Assert.InRange((double)firstOpaque, expected - 1, expected + 1);
    }

    private static IconImage[] ReadIcon(byte[] file)
    {
        Assert.Equal(0, BitConverter.ToUInt16(file, 0));
        Assert.Equal(1, BitConverter.ToUInt16(file, 2));
        var count = BitConverter.ToUInt16(file, 4);
        var images = new IconImage[count];
        for (var index = 0; index < count; index++)
        {
            var entry = 6 + index * 16;
            var width = file[entry] == 0 ? 256 : file[entry];
            var height = file[entry + 1] == 0 ? 256 : file[entry + 1];
            var bytes = BitConverter.ToInt32(file, entry + 8);
            var offset = BitConverter.ToInt32(file, entry + 12);
            Assert.Equal(32, BitConverter.ToUInt16(file, entry + 6));
            images[index] = DecodeImage(file, offset, bytes, width, height);
        }

        return images;
    }

    private static IconImage DecodeImage(byte[] file, int offset, int bytes, int width, int height)
    {
        Assert.Equal(40, BitConverter.ToInt32(file, offset));
        Assert.Equal(width, BitConverter.ToInt32(file, offset + 4));
        Assert.Equal(height * 2, BitConverter.ToInt32(file, offset + 8));
        Assert.Equal(32, BitConverter.ToInt16(file, offset + 14));
        var pixels = new byte[width * height * 4];
        var row = width * 4;
        var bitmap = offset + 40;
        for (var y = 0; y < height; y++)
        {
            var source = bitmap + (height - 1 - y) * row;
            for (var x = 0; x < width; x++)
            {
                var input = source + x * 4;
                var output = (y * width + x) * 4;
                pixels[output] = file[input + 2];
                pixels[output + 1] = file[input + 1];
                pixels[output + 2] = file[input];
                pixels[output + 3] = file[input + 3];
            }
        }

        Assert.True(bitmap + row * height <= offset + bytes);
        return new IconImage(width, pixels);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Adoracion.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }

    private readonly record struct IconImage(int Size, byte[] Pixels)
    {
        public Pixel Pixel(int x, int y)
        {
            var index = (y * Size + x) * 4;
            return new Pixel(Pixels[index], Pixels[index + 1], Pixels[index + 2], Pixels[index + 3]);
        }
    }

    private readonly record struct Pixel(byte Red, byte Green, byte Blue, byte Alpha);
}
