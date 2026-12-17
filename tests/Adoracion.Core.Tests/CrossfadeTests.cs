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

using Adoracion.Core.Playback;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;

namespace Adoracion.Core.Tests;

/// <summary>
/// Checks the crossfade ramp without an engine.
/// </summary>
public class CrossfadeTests
{
    /// <summary>
    /// Crossfade off starts the next item at the current volume.
    /// </summary>
    [Fact]
    public async Task Disabled_starts_at_the_current_volume()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var fade = new Crossfade(playback, new FakeSettingsStore(), clock);

        await fade.StartAsync("next.mp3", 70, 90);

        Assert.Contains("play:next.mp3", playback.Calls);
        Assert.Equal(70, playback.Volume);
        Assert.False(clock.IsRunning);
        clock.Tick();
        Assert.Equal(70, playback.Volume);
    }

    /// <summary>
    /// Crossfade on moves from the current volume toward the target in order.
    /// </summary>
    [Fact]
    public async Task Enabled_ramps_in_order()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        await fade.StartAsync("next.mp3", 40, 80);

        var volumes = playback.Calls.Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToList();
        clock.Tick();
        clock.Tick();
        volumes = playback.Calls.Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToList();
        var numbers = volumes.Select(call => int.Parse(call["volume:".Length..])).ToArray();
        Assert.Equal(new[] { 40, 60, 80 }, numbers);
        Assert.Equal(80, numbers[^1]);
    }

    /// <summary>
    /// Cancelling a ramp restores the target volume and ignores later ticks.
    /// </summary>
    [Fact]
    public async Task Cancel_restores_the_target_volume()
    {
        using var playback = new FakePlaybackService();
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        await fade.StartAsync("next.mp3", 80, 80);
        fade.Cancel();
        clock.Tick();

        Assert.Equal(80, playback.Volume);
        Assert.Equal("volume:80", playback.Calls.Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Crossfade off starts the next item at the current volume.
    /// </summary>
    [Fact]
    public async Task Transition_off_keeps_the_current_volume()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(70);
        var clock = new ManualPlaybackClock();
        var fade = new Crossfade(playback, new FakeSettingsStore(), clock);

        await fade.TransitionAsync("next.mp3", playback.Volume, fadeOut: true);

        Assert.Contains("play:next.mp3", playback.Calls);
        Assert.Equal(70, playback.Volume);
        Assert.DoesNotContain("volume:0", playback.Calls);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// Crossfade on fades the current item out, starts the next at silence, then fades up to the operator volume.
    /// </summary>
    [Fact]
    public async Task Transition_on_fades_out_before_the_next_item()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", playback.Volume, fadeOut: true);
        Finish(clock, transition);
        await transition;

        var calls = playback.Calls.ToList();
        var playAt = calls.IndexOf("play:next.mp3");
        var before = calls.Take(playAt).Where(call => call.StartsWith("volume:", StringComparison.Ordinal)).ToArray();
        Assert.True(playAt > 0);
        Assert.Contains("volume:40", before);
        Assert.Equal("volume:0", before[^1]);
        Assert.Equal(80, playback.Volume);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// The end of a track fades the next item in and leaves the finished item alone.
    /// </summary>
    [Fact]
    public async Task Transition_on_without_fade_out_starts_at_silence()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: false);
        Finish(clock, transition);
        await transition;

        var calls = playback.Calls.ToList();
        var playAt = calls.IndexOf("play:next.mp3");
        Assert.Equal("volume:0", calls.Take(playAt).Last(call => call.StartsWith("volume:", StringComparison.Ordinal)));
        Assert.DoesNotContain(calls.Take(playAt), call => call == "volume:40");
        Assert.Equal(80, playback.Volume);
    }

    /// <summary>
    /// A slider move during the fade-out is the volume the next item rises to.
    /// </summary>
    [Fact]
    public async Task Slider_move_during_fade_out_changes_the_rise()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        fade.Follow(40);
        Finish(clock, transition);
        await transition;

        Assert.Equal(40, playback.Volume);
        Assert.Contains("play:next.mp3", playback.Calls);
    }

    /// <summary>
    /// Next and previous skip the quiet opening when the new item is long enough.
    /// </summary>
    [Fact]
    public async Task Next_skips_the_opening_silence()
    {
        using var playback = new FakePlaybackService { Duration = 180_000 };
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        Finish(clock, transition);
        await transition;

        var calls = playback.Calls.ToList();
        var playAt = calls.IndexOf("play:next.mp3");
        Assert.True(playAt > 0);
        Assert.Equal("seek:" + Crossfade.OpeningSkipMs, calls[playAt + 1]);
        Assert.Equal(80, playback.Volume);
    }

    /// <summary>
    /// The playback page's forward setting is how far Next seeks into the new item.
    /// </summary>
    [Fact]
    public async Task Next_seeks_the_stored_forward()
    {
        using var playback = new FakePlaybackService { Duration = 180_000 };
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        settings.SetSetting(SettingKeys.CrossfadeForward, "1500");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        Finish(clock, transition);
        await transition;

        Assert.Contains("seek:1500", playback.Calls);
        Assert.Equal(80, playback.Volume);
    }

    /// <summary>
    /// Zero keeps the new item at the start.
    /// </summary>
    [Fact]
    public async Task Next_at_zero_forward_stays_at_the_start()
    {
        using var playback = new FakePlaybackService { Duration = 180_000 };
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        settings.SetSetting(SettingKeys.CrossfadeForward, "0");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        Finish(clock, transition);
        await transition;

        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("seek:", StringComparison.Ordinal));
    }

    /// <summary>
    /// A missing or unreadable forward uses three seconds. A value outside the slider is clamped.
    /// </summary>
    [Fact]
    public void Forward_setting_falls_back_and_clamps()
    {
        var settings = new FakeSettingsStore();
        Assert.Equal(Crossfade.OpeningSkipMs, Crossfade.ReadForwardMs(settings));

        settings.SetSetting(SettingKeys.CrossfadeForward, "later");
        Assert.Equal(Crossfade.OpeningSkipMs, Crossfade.ReadForwardMs(settings));

        settings.SetSetting(SettingKeys.CrossfadeForward, "999999");
        Assert.Equal(Crossfade.ForwardMaximumMs, Crossfade.ReadForwardMs(settings));

        settings.SetSetting(SettingKeys.CrossfadeForward, "-5");
        Assert.Equal(Crossfade.ForwardMinimumMs, Crossfade.ReadForwardMs(settings));
    }

    /// <summary>
    /// A short item stays at the start. Seeking ahead would land on the end.
    /// </summary>
    [Fact]
    public async Task Next_keeps_a_short_item_at_the_start()
    {
        using var playback = new FakePlaybackService { Duration = 2_000 };
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        Finish(clock, transition);
        await transition;

        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("seek:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Pause fades to silence. Resume fades back to the operator volume.
    /// </summary>
    [Fact]
    public async Task Fade_out_and_fade_in_move_in_order()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var down = fade.FadeOutAsync(80);
        Finish(clock, down);
        Assert.True(await down);
        Assert.Equal(0, playback.Volume);

        var up = fade.FadeInAsync(80);
        Finish(clock, up);
        Assert.True(await up);
        Assert.Equal(80, playback.Volume);
        Assert.False(clock.IsRunning);
    }

    /// <summary>
    /// The outgoing picture is copied after the volume fade and before the engine opens the next file.
    /// </summary>
    [Fact]
    public async Task Transition_copies_the_outgoing_picture_before_the_next_file_opens()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);
        var volumeAtCopy = -1;
        var alreadyPlaying = true;

        var transition = fade.TransitionAsync("next.mp4", 80, fadeOut: true, () =>
        {
            volumeAtCopy = playback.Volume;
            alreadyPlaying = playback.Calls.Any(call => call.StartsWith("play:", StringComparison.Ordinal));
        });
        Finish(clock, transition);
        await transition;

        Assert.Equal(0, volumeAtCopy);
        Assert.False(alreadyPlaying);
        Assert.Contains("play:next.mp4", playback.Calls);
    }

    /// <summary>
    /// Stop during the fade-out restores the operator volume and does not start the next item.
    /// </summary>
    [Fact]
    public async Task Cancel_during_fade_out_does_not_start_the_next_item()
    {
        using var playback = new FakePlaybackService();
        playback.SetVolume(80);
        var clock = new ManualPlaybackClock();
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Crossfade, "true");
        var fade = new Crossfade(playback, settings, clock);

        var transition = fade.TransitionAsync("next.mp3", 80, fadeOut: true);
        fade.Cancel();
        clock.Tick();
        await transition;

        Assert.DoesNotContain(playback.Calls, call => call.StartsWith("play:", StringComparison.Ordinal));
        Assert.Equal(80, playback.Volume);
        Assert.False(clock.IsRunning);
    }

    private static void Finish(ManualPlaybackClock clock, Task transition)
    {
        var guard = 0;
        while (!transition.IsCompleted && guard++ < 40)
            clock.Tick();
    }
}
