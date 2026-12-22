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

using Adoracion.App.ViewModels;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// The text and wallpaper page writes the keys the audience window reads.
/// </summary>
public class TextWallpaperViewModelTests
{
    /// <summary>
    /// Save stores text, position, size, colors, shadow, and the background path. A bad color is refused.
    /// </summary>
    [Fact]
    public void Save_round_trips_appearance_and_refuses_an_invalid_color()
    {
        var store = new FakeSettingsStore();
        var page = new TextWallpaperViewModel(store);

        page.Text = "Draft";
        page.CancelCommand.Execute(null);
        Assert.Equal(AudienceAppearance.FallbackText, page.Text);
        Assert.Equal(string.Empty, store.GetSetting(SettingKeys.OverlayText));

        page.Text = "Praise";
        page.Position = "TopRight";
        page.FontSize = 32;
        page.TextAlpha = 80;
        page.TextColor = "#abc";
        page.TextColor = "#80AABBCC";
        page.TextColor = "#112233";
        page.Shadow = false;
        page.ShadowColor = "#445566";
        page.ShadowBlur = 4;
        page.ShadowDepth = 2;
        page.ShadowOpacity = 50;
        page.BackgroundEnabled = false;
        page.BackgroundPath = "bg.jpg";
        page.Border = true;

        page.TextColor = "nope";
        page.ShadowColor = "#12";

        Assert.Equal("#112233", page.TextColor);
        Assert.Equal("#445566", page.ShadowColor);

        page.SaveCommand.Execute(null);

        var read = AudienceAppearance.Read(store);
        Assert.Equal("Praise", read.Text);
        Assert.Equal("TopRight", read.Position);
        Assert.Equal(32, read.FontSize);
        Assert.Equal(80, read.TextAlpha);
        Assert.Equal("#112233", read.TextColor);
        Assert.False(read.Shadow);
        Assert.Equal("#445566", read.ShadowColor);
        Assert.Equal(4, read.ShadowBlur);
        Assert.Equal(2, read.ShadowDepth);
        Assert.Equal(50, read.ShadowOpacity);
        Assert.False(read.BackgroundEnabled);
        Assert.Equal("bg.jpg", read.BackgroundPath);
        Assert.True(read.Border);
        Assert.Equal("False", store.GetSetting(SettingKeys.EnableTextShadow));
        Assert.Equal("32", store.GetSetting(SettingKeys.OverlayFontSize));
    }

    /// <summary>
    /// A swatch and a monitor cell update the draft. An unknown value is ignored.
    /// </summary>
    [Fact]
    public void Swatch_and_position_choices_update_the_draft()
    {
        var page = new TextWallpaperViewModel(new FakeSettingsStore());

        page.ChooseTextColorCommand.Execute("#FF0000");
        page.ChooseShadowColorCommand.Execute("#0000FF");
        page.ChoosePositionCommand.Execute("CenterLeft");
        page.ChoosePositionCommand.Execute("Center");
        page.ChooseTextColorCommand.Execute("nope");
        page.ChoosePositionCommand.Execute("Middle");

        Assert.Equal("#FF0000", page.TextColor);
        Assert.Equal("#0000FF", page.ShadowColor);
        Assert.Equal("Center", page.Position);
        Assert.Contains("CenterLeft", TextWallpaperViewModel.PositionNames);
        Assert.Contains("CenterRight", TextWallpaperViewModel.PositionNames);
        Assert.Contains("#FFFFFF", TextWallpaperViewModel.Palette);

        page.TextColor = "00ffff";
        Assert.Equal("#00ffff", page.TextColor);
        Assert.Equal("Add depth and legibility behind overlay text.", page.ShadowDescription);
        Assert.Equal("Add an outline stroke around the overlay text.", page.BorderDescription);
        Assert.Equal("On", page.OnText);
        Assert.Equal("Off", page.OffText);

        var store = new FakeSettingsStore();
        var stored = new TextWallpaperViewModel(store);
        stored.Text = "Not yet";
        stored.ChoosePositionCommand.Execute("TopRight");
        stored.ChooseTextColorCommand.Execute("#FF0000");
        stored.Shadow = false;
        stored.FontSize = 32;

        Assert.Equal(string.Empty, store.GetSetting(SettingKeys.OverlayText));
        Assert.Equal("TopRight", store.GetSetting(SettingKeys.OverlayPosition));
        Assert.Equal("#FF0000", store.GetSetting(SettingKeys.OverlayTextColor));
        Assert.Equal("False", store.GetSetting(SettingKeys.EnableTextShadow));
        Assert.Equal("32", store.GetSetting(SettingKeys.OverlayFontSize));
    }

    /// <summary>
    /// Browsing an image stores its path. Cancelling the picker leaves the path alone.
    /// </summary>
    [Fact]
    public async Task Browse_stores_the_chosen_image_path()
    {
        var store = new FakeSettingsStore();
        var skipped = new TextWallpaperViewModel(store, pickImage: () => System.Threading.Tasks.Task.FromResult<string?>(null));
        await skipped.BrowseCommand.ExecuteAsync(null);
        Assert.Equal(string.Empty, store.GetSetting(SettingKeys.BackgroundImagePath));

        var page = new TextWallpaperViewModel(store, pickImage: () => System.Threading.Tasks.Task.FromResult<string?>("wall.png"));
        await page.BrowseCommand.ExecuteAsync(null);

        Assert.Equal("wall.png", page.BackgroundPath);
        Assert.Equal("wall.png", store.GetSetting(SettingKeys.BackgroundImagePath));
    }
}
