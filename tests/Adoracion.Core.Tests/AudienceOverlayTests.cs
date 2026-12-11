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
using Adoracion.Core.Input;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Overlay appearance, background, text, and the control timeout.
/// </summary>
public class AudienceOverlayTests
{
    /// <summary>
    /// Each appearance key is read, and a bad number uses the default.
    /// </summary>
    [Fact]
    public void Each_key_is_read_and_a_bad_number_uses_the_default()
    {
        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.OverlayPosition, "TopRight");
        store.SetSetting(SettingKeys.OverlayText, "Praise");
        store.SetSetting(SettingKeys.OverlayFontSize, "32");
        store.SetSetting(SettingKeys.OverlayTextAlpha, "80");
        store.SetSetting(SettingKeys.OverlayTextColor, "#112233");
        store.SetSetting(SettingKeys.EnableTextShadow, "False");
        store.SetSetting(SettingKeys.OverlayShadowColor, "#445566");
        store.SetSetting(SettingKeys.OverlayShadowBlur, "4");
        store.SetSetting(SettingKeys.OverlayShadowDepth, "2");
        store.SetSetting(SettingKeys.OverlayShadowOpacity, "50");
        store.SetSetting(SettingKeys.EnableBackgroundImage, "False");
        store.SetSetting(SettingKeys.BackgroundImagePath, "bg.jpg");
        store.SetSetting(SettingKeys.EnableTextBorder, "True");

        var appearance = AudienceAppearance.Read(store);

        Assert.Equal("TopRight", appearance.Position);
        Assert.Equal("Praise", appearance.Text);
        Assert.Equal(32, appearance.FontSize);
        Assert.Equal(80, appearance.TextAlpha);
        Assert.Equal("#112233", appearance.TextColor);
        Assert.False(appearance.Shadow);
        Assert.Equal("#445566", appearance.ShadowColor);
        Assert.Equal(4, appearance.ShadowBlur);
        Assert.Equal(2, appearance.ShadowDepth);
        Assert.Equal(50, appearance.ShadowOpacity);
        Assert.False(appearance.BackgroundEnabled);
        Assert.Equal("bg.jpg", appearance.BackgroundPath);
        Assert.True(appearance.Border);

        store.SetSetting(SettingKeys.OverlayFontSize, "nope");
        Assert.Equal(AudienceAppearance.DefaultFontSize, AudienceAppearance.Read(store).FontSize);
    }

    /// <summary>
    /// The background shows only when it is enabled and the file exists. Empty text uses the fallback verse.
    /// </summary>
    [Fact]
    public void Background_and_text_follow_the_settings()
    {
        var path = Path.GetTempFileName();
        try
        {
            var on = Overlay(background: "True", path, text: "");
            var shown = new AudienceOverlayViewModel(new FakePlaybackService(), on, new QueueScheduler(), _ => true);
            Assert.True(shown.ShowBackground);
            Assert.Equal(path, shown.BackgroundPath);
            Assert.Equal(AudienceAppearance.FallbackText, shown.Text);
            Assert.Equal("TopRight", shown.Position);

            var missing = Overlay(background: "True", path, text: "Amen");
            var hidden = new AudienceOverlayViewModel(new FakePlaybackService(), missing, new QueueScheduler(), _ => false);
            Assert.False(hidden.ShowBackground);
            Assert.Null(hidden.BackgroundPath);
            Assert.Equal("Amen", hidden.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Mouse move shows the controls. The scheduled timeout hides them. Play and space reach the transport.
    /// </summary>
    [Fact]
    public void Controls_show_on_mouse_move_and_play_reaches_the_transport()
    {
        var playback = new FakePlaybackService();
        var scheduler = new QueueScheduler();
        var overlay = new AudienceOverlayViewModel(playback, AudienceAppearance.Read(new FakeSettingsStore()), scheduler, _ => false);

        overlay.MouseMove();
        Assert.True(overlay.ControlsVisible);
        scheduler.Pending.Dequeue().Invoke();
        Assert.False(overlay.ControlsVisible);

        overlay.PlayPauseCommand.Execute(null);
        overlay.Press(OperatorKey.Space, OperatorModifiers.None);
        Assert.Equal(new[] { "play", "pause" }, playback.Calls);
    }

    /// <summary>
    /// The close command raises CloseRequested, and a pending hide of the controls does not cancel it.
    /// </summary>
    [Fact]
    public void Close_raises_the_request_without_touching_the_transport()
    {
        var playback = new FakePlaybackService();
        var overlay = new AudienceOverlayViewModel(playback, AudienceAppearance.Read(new FakeSettingsStore()), new QueueScheduler(), _ => false);
        var requests = 0;
        overlay.CloseRequested += (_, _) => requests++;

        overlay.MouseMove();
        overlay.CloseCommand.Execute(null);

        Assert.Equal(1, requests);
        Assert.Empty(playback.Calls);
    }

    /// <summary>
    /// A playback start asks for the audience window, so a closed window comes back.
    /// </summary>
    [Fact]
    public async Task Playback_start_requests_the_audience_window()
    {
        var playback = new FakePlaybackService();
        var audience = new AudienceViewModel(playback);
        var requests = 0;
        audience.ShowRequested += (_, _) => requests++;

        await playback.PlayAsync("hymn.mp3");
        playback.Stop();

        Assert.Equal(1, requests);
    }

    private static AudienceAppearance Overlay(string background, string path, string text)
    {
        var store = new FakeSettingsStore();
        store.SetSetting(SettingKeys.EnableBackgroundImage, background);
        store.SetSetting(SettingKeys.BackgroundImagePath, path);
        store.SetSetting(SettingKeys.OverlayText, text);
        store.SetSetting(SettingKeys.OverlayPosition, "TopRight");
        return AudienceAppearance.Read(store);
    }

    private sealed class QueueScheduler : IUiScheduler
    {
        public Queue<Action> Pending { get; } = new();

        public void Post(Action action) => Pending.Enqueue(action);
    }
}
