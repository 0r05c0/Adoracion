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
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.App.Views;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Media;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;

namespace Adoracion.UITests;

/// <summary>
/// The player layout comes from the theme, and views do not carry their own colors.
/// </summary>
public class PlayerLayoutTests
{
    /// <summary>
    /// Views have no hex colors, inline geometry, local styles, or static theme resources.
    /// </summary>
    [AvaloniaFact]
    public void Views_follow_the_theme_rules()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "src", "Adoracion.App", "Views")))
            root = root.Parent;

        Assert.NotNull(root);
        var patterns = new[]
        {
            new Regex("#[0-9A-Fa-f]{3,8}", RegexOptions.CultureInvariant),
            new Regex("Data=\"[Mm]", RegexOptions.CultureInvariant),
            new Regex("<Style", RegexOptions.CultureInvariant),
            new Regex("\\.Styles>", RegexOptions.CultureInvariant),
            new Regex("StaticResource (?!\\w+Converter)", RegexOptions.CultureInvariant)
        };
        foreach (var file in Directory.GetFiles(Path.Combine(root.FullName, "src", "Adoracion.App", "Views"), "*.axaml"))
        {
            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (var pattern in patterns)
                    Assert.False(pattern.IsMatch(lines[index]), $"{Path.GetFileName(file)}:{index + 1} {lines[index].Trim()}");
            }
        }
    }

    /// <summary>
    /// The operator window exposes every named part, and play is bound.
    /// </summary>
    [AvaloniaFact]
    public void Operator_parts_exist()
    {
        var window = new MainWindow();
        window.Show();
        var names = window.GetVisualDescendants().OfType<Control>().Select(control => control.Name).ToHashSet();
        foreach (var part in new[]
                 {
                     "PART_TitleBarSlot", "PART_LibrarySlot", "PART_PlaylistSlot", "PART_TransportSlot",
                     "PART_DragArea", "PART_Logo", "PART_DisplayPicker", "PART_Settings", "PART_Minimize",
                     "PART_Maximize", "PART_Close", "PART_Seek", "PART_NowPlaying", "PART_Levels", "PART_Preview", "PART_PreviewBezel", "PART_LibraryPreview", "PART_LibraryPreviewBezel", "PART_Previous",
                     "PART_PlayPause", "PART_Stop", "PART_Next", "PART_Volume", "PART_Mute",
                     "PART_Title", "PART_FileActions", "PART_Open", "PART_Save", "PART_Crossfade", "PART_Shuffle", "PART_Clear"
                 })
        {
            Assert.Contains(part, names);
        }

        window.Close();
    }

    /// <summary>
    /// A published level changes the painted height of that transport bar. Silence stays short.
    /// </summary>
    [AvaloniaFact]
    public void Operator_bars_follow_published_levels()
    {
        var playback = new LevelPlayback();
        using var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), new IdleClock(), new PlaylistSession());
        var window = new MainWindow { DataContext = player, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var bars = window.GetVisualDescendants().OfType<LevelBar>().ToList();
        Assert.Equal(VisualizerBars.CardCount, bars.Count);
        Assert.All(bars, bar => Assert.InRange(bar.Child!.Bounds.Height, 3, 6));
        Assert.All(bars, bar => AssertCentered(bar));

        var loud = new double[VisualizerBars.CardCount];
        loud[0] = 1;
        playback.Publish(loud);
        window.UpdateLayout();

        Assert.InRange(bars[0].Child!.Bounds.Height, 26, 28);
        Assert.InRange(bars[1].Child!.Bounds.Height, 3, 6);
        AssertCentered(bars[0]);
        AssertCentered(bars[1]);
        Assert.True(bars[1].Child!.Bounds.Y > 1);
        window.Close();
    }

    /// <summary>
    /// The transport card uses the theme gradient, and a press anywhere on it switches the time.
    /// </summary>
    [AvaloniaFact]
    public void Level_card_uses_the_theme_gradient_and_toggles_the_time()
    {
        var playback = new LevelPlayback { Duration = 120_000, Time = 70_000, IsPlaying = true };
        var clock = new TickClock();
        using var player = new PlayerViewModel(playback, new IdlePicker(), new ImmediateScheduler(), clock, new PlaylistSession());
        var window = new MainWindow { DataContext = player, Width = 1100, Height = 720 };
        window.Show();
        playback.RaiseState();
        clock.Tick();
        window.UpdateLayout();

        var levels = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Levels");
        var gradient = Assert.IsAssignableFrom<ILinearGradientBrush>(levels.Background);
        Assert.Equal(Color.Parse("#02003A"), gradient.GradientStops[0].Color);
        Assert.Equal(Color.Parse("#00000e"), gradient.GradientStops[1].Color);

        var time = levels.GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Equal(player.RemainingText, time.Text);
        Assert.NotEqual(player.CurrentTimeText, player.RemainingText);

        Press(levels, window);
        window.UpdateLayout();
        Assert.Equal(player.CurrentTimeText, time.Text);

        Press(levels, window);
        window.UpdateLayout();
        Assert.Equal(player.RemainingText, time.Text);
        window.Close();
    }

    /// <summary>
    /// The playing file name sits between the seek bar and the visualizer, in the v1 weight, size, and color.
    /// </summary>
    [AvaloniaFact]
    public void Playing_name_sits_between_the_seek_bar_and_the_visualizer()
    {
        var session = new PlaylistSession();
        session.Insert(new MediaFile { Name = "184. Nunca te rindas.mp4", FilePath = "184. Nunca te rindas.mp4", Type = MediaType.Video });
        using var player = new PlayerViewModel(new IdlePlayback(), new IdlePicker(), new ImmediateScheduler(), new IdleClock(), session);
        var window = new MainWindow { DataContext = player, Width = 1100, Height = 720 };
        window.Show();
        window.UpdateLayout();

        var title = window.GetVisualDescendants().OfType<TextBlock>().First(block => block.Name == "PART_NowPlaying");
        var seek = window.GetVisualDescendants().OfType<Slider>().First(slider => slider.Name == "PART_Seek");
        var levels = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Levels");
        Assert.Equal(string.Empty, title.Text);
        Assert.True(seek.TranslatePoint(new Point(0, seek.Bounds.Height), window)!.Value.Y <= title.TranslatePoint(default, window)!.Value.Y);
        Assert.True(title.TranslatePoint(new Point(0, title.Bounds.Height), window)!.Value.Y <= levels.TranslatePoint(default, window)!.Value.Y);
        Assert.Equal(16, title.FontSize);
        Assert.Equal(FontWeight.Bold, title.FontWeight);
        Assert.Equal(Avalonia.Media.Color.Parse("#FFFFFF"), Assert.IsAssignableFrom<ISolidColorBrush>(title.Foreground).Color);

        session.BeginPlayback(0);
        window.UpdateLayout();
        Assert.Equal("184. Nunca te rindas.mp4", title.Text);

        session.StopPlayback();
        window.UpdateLayout();
        Assert.Equal(string.Empty, title.Text);
        window.Close();
    }

    /// <summary>
    /// The seek and volume sliders draw a track, a filled part up to the value, and a round thumb.
    /// </summary>
    [AvaloniaFact]
    public void Sliders_draw_a_track_a_fill_and_a_thumb()
    {
        var window = new MainWindow { Width = 900, Height = 600 };
        window.Show();
        foreach (var name in new[] { "PART_Seek", "PART_Volume" })
        {
            var slider = window.GetVisualDescendants().OfType<Slider>().First(candidate => candidate.Name == name);
            slider.Minimum = 0;
            slider.Maximum = 100;
            slider.Value = 50;
            slider.UpdateLayout();

            var thumb = slider.GetVisualDescendants().OfType<Thumb>().Single();
            var fill = slider.GetVisualDescendants().OfType<RepeatButton>().First(button => button.Name == "PART_DecreaseButton");
            Assert.True(slider.Bounds.Height >= 20, name + " height " + slider.Bounds.Height);
            Assert.Equal(14, thumb.Bounds.Width);
            Assert.Equal(14, thumb.Bounds.Height);
            Assert.InRange(fill.Bounds.Width, slider.Bounds.Width * 0.4, slider.Bounds.Width * 0.6);
            var fillColor = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(fill.GetVisualDescendants().OfType<Border>().First().Background);
            Assert.Equal(Avalonia.Media.Color.Parse("#1e4ddc"), fillColor.Color);
        }

        window.Close();
    }

    /// <summary>
    /// An open display list marks the current screen with a dot and leaves the row dark.
    /// </summary>
    [AvaloniaFact]
    public void Open_display_list_marks_the_selection_with_a_dot()
    {
        var window = new MainWindow { Width = 900, Height = 600 };
        window.Show();
        var combo = window.GetVisualDescendants().OfType<ComboBox>().First(box => box.Name == "PART_DisplayPicker");
        combo.ItemsSource = new[] { "screen-0 (Primary)", "screen-1 (Secondary)" };
        combo.SelectedIndex = 0;
        combo.IsDropDownOpen = true;
        window.UpdateLayout();

        var items = window.GetVisualDescendants().OfType<ComboBoxItem>().ToList();
        Assert.Equal(2, items.Count);
        var selected = Assert.Single(items, item => item.IsSelected);
        var bullet = selected.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Single(shape => shape.Name == "SelectedBullet");
        Assert.True(bullet.IsVisible);
        Assert.False(items.Single(item => !item.IsSelected).GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Single(shape => shape.Name == "SelectedBullet").IsVisible);

        var accent = Avalonia.Media.Color.Parse("#1e4ddc");
        Assert.NotEqual(accent, BrushColor(selected.Background));
        foreach (var border in selected.GetVisualDescendants().OfType<Border>())
            Assert.NotEqual(accent, BrushColor(border.Background));
        foreach (var presenter in selected.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>())
            Assert.NotEqual(accent, BrushColor(presenter.Background));

        window.Close();
    }

    /// <summary>
    /// The empty state shows only when the playlist has no rows.
    /// </summary>
    [AvaloniaFact]
    public void Empty_playlist_shows_the_empty_state()
    {
        var session = new PlaylistSession();
        var viewModel = new PlaylistViewModel(session, new IdlePlayback(), new IdleDialog());
        var view = new PlaylistView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 480, Height = 320 };
        window.Show();

        var empty = view.FindControl<Control>("PlaylistEmpty");
        Assert.NotNull(empty);
        Assert.True(empty.IsVisible);

        session.Insert(new MediaFile { Name = "Holy", FilePath = "holy.mp3" });
        viewModel.Refresh();
        Assert.False(empty.IsVisible);
        window.Close();
    }

    private static Avalonia.Media.Color BrushColor(Avalonia.Media.IBrush? brush) =>
        brush is Avalonia.Media.ISolidColorBrush solid ? solid.Color : default;

    private static void AssertCentered(LevelBar bar)
    {
        var child = bar.Child!;
        var expected = (bar.Bounds.Height - child.Bounds.Height) / 2;
        Assert.InRange(child.Bounds.Y, expected - 1, expected + 1);
    }

    private static void Press(Control origin, Window window)
    {
        var at = origin.TranslatePoint(new Point(origin.Bounds.Width / 2, origin.Bounds.Height / 2), window)!.Value;
        origin.RaiseEvent(new PointerPressedEventArgs(
            origin,
            new Pointer(1, PointerType.Mouse, true),
            window,
            at,
            1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));
    }

    /// <summary>
    /// Replacing TransportBarTheme moves the stop button in front of play.
    /// </summary>
    [AvaloniaFact]
    public void Theme_decides_transport_button_order()
    {
        var template = new FuncControlTemplate<TransportBar>((_, scope) =>
        {
            var stop = new Button { Name = "PART_Stop", Width = 40, Height = 24 };
            var play = new Button { Name = "PART_PlayPause", Width = 40, Height = 24 };
            scope.Register("PART_Stop", stop);
            scope.Register("PART_PlayPause", play);
            return new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Children = { stop, play }
            };
        });
        var theme = new ControlTheme(typeof(TransportBar));
        theme.Setters.Add(new Setter(TemplatedControl.TemplateProperty, template));
        var overlay = new Styles();
        overlay.Resources["TransportBarTheme"] = theme;
        Application.Current!.Styles.Add(overlay);
        try
        {
            Assert.True(Application.Current.TryGetResource("TransportBarTheme", null, out var resource));
            var bar = new TransportBar { Theme = (ControlTheme)resource!, Width = 200, Height = 40 };
            var window = new Window { Content = bar, Width = 240, Height = 80 };
            window.Show();
            var stop = bar.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_Stop");
            var play = bar.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PART_PlayPause");
            Assert.True(stop.Bounds.X < play.Bounds.X);
            window.Close();
        }
        finally
        {
            Application.Current.Styles.Remove(overlay);
        }
    }

    private sealed class LevelPlayback : IPlaybackService
    {
        private double[] _levels = [];

        public bool IsPlaying { get; set; }

        public long Time { get; set; }

        public long Duration { get; set; }

        public IReadOnlyList<double> VisualizerLevels => _levels;

        public event EventHandler? PlaybackStateChanged;

        public void RaiseState() => PlaybackStateChanged?.Invoke(this, EventArgs.Empty);

        public event EventHandler? VisualizerChanged;

        public void Publish(double[] levels)
        {
            _levels = levels;
            VisualizerChanged?.Invoke(this, EventArgs.Empty);
        }

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
        }

        public void Stop()
        {
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => Time;

        public void SetTime(long time) => Time = time;

        public long GetDuration() => Duration;

        public void Dispose()
        {
        }
    }

    private sealed class IdlePicker : IFilePickerService
    {
        public Task<string?> PickMediaFileAsync() => Task.FromResult<string?>(null);
    }

    private sealed class IdleClock : IPlaybackClock
    {
        public void Start(Action tick)
        {
        }

        public void Stop()
        {
        }
    }

    private sealed class TickClock : IPlaybackClock
    {
        private Action? _tick;

        public void Start(Action tick) => _tick = tick;

        public void Stop() => _tick = null;

        public void Tick() => _tick?.Invoke();
    }

    private sealed class IdlePlayback : IPlaybackService
    {
        public bool IsPlaying => false;

        public event EventHandler? PlaybackStateChanged
        {
            add { }
            remove { }
        }

        public Task PlayAsync(string filePath, CancellationToken token = default) => Task.CompletedTask;

        public void TogglePlayPause()
        {
        }

        public void Stop()
        {
        }

        public void SetVolume(int volume)
        {
        }

        public long GetTime() => 0;

        public void SetTime(long time)
        {
        }

        public long GetDuration() => 0;

        public void Dispose()
        {
        }
    }

    private sealed class IdleDialog : IDialogService
    {
        public Task<DialogOutcome> ConfirmAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> AlertAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);

        public Task<DialogOutcome> ShowErrorAsync(string message, string title) => Task.FromResult(DialogOutcome.Accept);
    }
}
