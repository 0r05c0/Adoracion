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
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Input;
using Adoracion.App.Services;
using Adoracion.App.ViewModels;
using Adoracion.Core.Displays;
using Adoracion.Core.Media;

namespace Adoracion.App.Views;

/// <summary>
/// The always-on-top card. Closing it returns to the operator window. The audience window stays up.
/// </summary>
public partial class MiniPlayerWindow : Window
{
    private const int EdgeInset = 24;

    private readonly List<Window> _parked = new();
    private Window? _operator;
    private PlayerViewModel? _player;
    private PlaylistViewModel? _playlist;
    private OperatorHotkeys? _hotkeys;
    private MiniPlayer? _card;
    private AudienceViewModel? _audience;
    private AudienceOverlayViewModel? _overlay;
    private VideoFrame? _lastPreviewFrame;
    private PixelPoint? _stored;
    private bool _open;
    private bool _allowClose;
    private int _pulling;
    private int _closed;

    /// <summary>
    /// Creates the card. It stays hidden until the operator opens it.
    /// </summary>
    public MiniPlayerWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        _card = this.FindControl<MiniPlayer>("Card");
        UseAvailableMemory(ImageMemoryBudget.AvailableBytes());
        Opened += (_, _) => UseAvailableMemory(ImageMemoryBudget.AvailableBytes());
    }

    /// <summary>
    /// Chooses the blurred glass background when <paramref name="availableBytes"/> is above the low-RAM line.
    /// A 4 GB machine stays on the solid card.
    /// </summary>
    /// <param name="availableBytes">The bytes the runtime can use.</param>
    public void UseAvailableMemory(long availableBytes)
    {
        var glass = !ImageMemoryBudget.IsLowRam(availableBytes);
        if (_card is not null)
            _card.UsesGlass = glass;

        TransparencyLevelHint = glass
            ? new WindowTransparencyLevelCollection(
            [
                WindowTransparencyLevel.AcrylicBlur,
                WindowTransparencyLevel.Blur,
                WindowTransparencyLevel.Transparent
            ])
            : new WindowTransparencyLevelCollection([WindowTransparencyLevel.Transparent]);

        if (this.TryFindResource("PanelBackground", out var fallback) && fallback is IBrush brush)
            TransparencyBackgroundFallback = brush;
    }

    /// <summary>
    /// Gets the preview surface on the card, when the theme includes one.
    /// </summary>
    public VideoSurface? Preview =>
        this.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.Name == "PART_Preview")
            ?.GetVisualDescendants().OfType<VideoSurface>().FirstOrDefault();

    /// <summary>
    /// Paints a video frame on the card preview, and keeps it for the next show.
    /// </summary>
    /// <param name="frame">The BGRA frame from the engine.</param>
    public void ShowPreviewFrame(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _lastPreviewFrame = frame;
        if (!IsVisible || _player is { ShowMiniature: false })
            return;

        Preview?.PresentPreview(frame);
    }

    /// <summary>
    /// Makes the card preview show the same picture as the audience window.
    /// </summary>
    /// <param name="audience">The audience state.</param>
    public void MatchAudience(AudienceViewModel audience)
    {
        _audience = audience ?? throw new ArgumentNullException(nameof(audience));
        if (!string.IsNullOrWhiteSpace(audience.MiniaturePath) || !audience.IsVideoVisible)
            _lastPreviewFrame = null;

        PaintPreview();
        Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Follows the audience idle wallpaper and verse, so the card preview shows them while nothing is playing.
    /// </summary>
    /// <param name="overlay">The audience overlay.</param>
    public void UseOverlay(AudienceOverlayViewModel overlay)
    {
        if (_overlay is not null)
            _overlay.PropertyChanged -= OnOverlayChanged;

        _overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
        _overlay.PropertyChanged += OnOverlayChanged;
        PaintPreview();
        Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Connects the card to the operator window that already owns playback.
    /// </summary>
    /// <param name="operatorWindow">The window this card hides and restores.</param>
    /// <param name="player">The transport the operator window already uses.</param>
    /// <param name="playlist">The playlist the operator window already uses.</param>
    /// <param name="hotkeys">The shortcuts already attached to the operator window. Null skips keys.</param>
    public void Attach(Window operatorWindow, PlayerViewModel player, PlaylistViewModel playlist, OperatorHotkeys? hotkeys)
    {
        _operator = operatorWindow ?? throw new ArgumentNullException(nameof(operatorWindow));
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _hotkeys = hotkeys;
        DataContext = player;
        player.PropertyChanged += OnPlayerChanged;
        playlist.PropertyChanged += OnPlaylistChanged;
        if (playlist.Items is INotifyCollectionChanged items)
            items.CollectionChanged += (_, _) => PullPlaylist();

        if (_card is not null)
        {
            _card.PropertyChanged += OnCardChanged;
            _card.RowPlayed += OnRowPlayed;
        }

        PullPlaylist();
        _operator.Closed += (_, _) => Shutdown();
    }

    /// <summary>
    /// Closes the card for good. A hidden card must not keep the process alive.
    /// </summary>
    public void Shutdown()
    {
        if (_closed > 0)
            return;

        _allowClose = true;
        Close();
    }

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_allowClose || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
            return;

        e.Cancel = true;
        _player?.ShowOperatorCommand.Execute(null);
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _closed++;
        if (_player is not null)
            _player.PropertyChanged -= OnPlayerChanged;
        if (_playlist is not null)
            _playlist.PropertyChanged -= OnPlaylistChanged;
        if (_overlay is not null)
            _overlay.PropertyChanged -= OnOverlayChanged;

        base.OnClosed(e);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnKey(object? sender, KeyEventArgs e) => WindowHotkey.Handle(e, _hotkeys);

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsMiniPlayerOpen) && _player is not null)
            ApplyOpen(_player.IsMiniPlayerOpen);
        else if (e.PropertyName == nameof(PlayerViewModel.ShowMiniature) && _open)
        {
            UpdateLayout();
            Position = BringInside(Position);
            Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
        }
    }

    private void OnOverlayChanged(object? sender, PropertyChangedEventArgs e) => PaintPreview();

    private void RepaintPreview()
    {
        if (!IsVisible)
            return;

        UpdateLayout();
        PaintPreview();
    }

    private void PaintPreview()
    {
        if (!IsVisible || _player is { ShowMiniature: false })
            return;

        var preview = Preview;
        if (preview is null)
            return;

        var host = preview.FindAncestorOfType<Border>();
        AudiencePreviewPainter.Paint(preview, host, RenderScaling, _audience, _overlay, _lastPreviewFrame, 380, 214);
    }

    private void OnPlaylistChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlaylistViewModel.NowPlayingTitle)
            or nameof(PlaylistViewModel.CountText)
            or nameof(PlaylistViewModel.EmptyText)
            or nameof(PlaylistViewModel.IsShuffleOn)
            or nameof(PlaylistViewModel.SelectedItem)
            or nameof(PlaylistViewModel.IsEmpty))
            PullPlaylist();
    }

    private void OnCardChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        var playlist = _playlist;
        var card = _card;
        if (_pulling > 0 || playlist is null || card is null)
            return;

        if (e.Property == MiniPlayer.IsShuffleOnProperty && playlist.IsShuffleOn != card.IsShuffleOn)
            playlist.IsShuffleOn = card.IsShuffleOn;
        else if (e.Property == MiniPlayer.SelectedItemProperty && !ReferenceEquals(playlist.SelectedItem, card.SelectedItem))
            playlist.SelectedItem = card.SelectedItem as PlaylistItem;
    }

    private void OnRowPlayed(PlaylistItem item) => _ = _playlist?.PlayRowAsync(item);

    private void PullPlaylist()
    {
        var card = _card;
        var playlist = _playlist;
        if (card is null || playlist is null)
            return;

        _pulling++;
        try
        {
            card.Items = playlist.Items;
            card.NowPlayingTitle = playlist.NowPlayingTitle;
            card.CountText = playlist.CountText;
            card.EmptyText = playlist.EmptyText;
            card.IsShuffleOn = playlist.IsShuffleOn;
            card.SelectedItem = playlist.SelectedItem;
            card.PreviousCommand = playlist.PlayPreviousCommand;
            card.NextCommand = playlist.PlayNextCommand;
        }
        finally
        {
            _pulling--;
        }
    }

    private void ApplyOpen(bool open)
    {
        if (_operator is null || open == _open)
            return;

        _open = open;
        if (open)
            ShowCard();
        else
            RestoreOperator();
    }

    private void ShowCard()
    {
        ParkOwned();
        _operator!.Hide();
        ShowInTaskbar = true;
        if (!IsVisible)
            Show();

        UpdateLayout();
        Position = _stored is { } stored ? BringInside(stored) : BottomRight();
        PaintPreview();
        Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
    }

    private void RestoreOperator()
    {
        if (IsVisible)
            _stored = Position;

        _operator!.Show();
        _operator.Activate();
        ShowInTaskbar = false;
        Hide();
        RestoreOwned();
    }

    private void ParkOwned()
    {
        _parked.Clear();
        var ownedWindows = new List<Window>();
        foreach (var owned in _operator!.OwnedWindows)
            ownedWindows.Add(owned);

        foreach (var owned in ownedWindows)
        {
            if (!owned.IsVisible)
                continue;

            _parked.Add(owned);
            owned.Hide();
        }
    }

    private void RestoreOwned()
    {
        foreach (var owned in _parked)
        {
            if (_closed > 0 || _operator is null)
                break;

            // Show without an owner drops the relationship, so the next hide would miss this window.
            owned.Show(_operator);
        }

        _parked.Clear();
    }

    private PixelPoint BottomRight()
    {
        var screen = ScreenHolding(_operator!);
        if (screen is null)
            return new PixelPoint(EdgeInset, EdgeInset);

        var scale = screen.Scale <= 0 ? 1 : screen.Scale;
        var width = Math.Max(1, (int)Math.Round(Bounds.Width * scale));
        var height = Math.Max(1, (int)Math.Round(Bounds.Height * scale));
        var inset = (int)Math.Round(EdgeInset * scale);
        return new PixelPoint(
            screen.WorkX + screen.WorkWidth - width - inset,
            screen.WorkY + screen.WorkHeight - height - inset);
    }

    private PixelPoint BringInside(PixelPoint point)
    {
        var screens = new AvaloniaDisplayLayout(Screens).Screens;
        foreach (var screen in screens)
        {
            if (point.X >= screen.X && point.X < screen.X + screen.Width
                && point.Y >= screen.Y && point.Y < screen.Y + screen.Height)
                return point;
        }

        var home = ScreenHolding(_operator!) ?? (screens.Count == 0 ? null : screens[0]);
        if (home is null)
            return point;

        var scale = home.Scale <= 0 ? 1 : home.Scale;
        var width = Math.Max(1, (int)Math.Round(Bounds.Width * scale));
        var height = Math.Max(1, (int)Math.Round(Bounds.Height * scale));
        var x = Math.Clamp(point.X, home.WorkX, Math.Max(home.WorkX, home.WorkX + home.WorkWidth - width));
        var y = Math.Clamp(point.Y, home.WorkY, Math.Max(home.WorkY, home.WorkY + home.WorkHeight - height));
        return new PixelPoint(x, y);
    }

    private static DisplayScreen? ScreenHolding(Window window)
    {
        var screens = new AvaloniaDisplayLayout(window.Screens).Screens;
        var point = window.Position;
        foreach (var screen in screens)
        {
            if (point.X >= screen.X && point.X < screen.X + screen.Width
                && point.Y >= screen.Y && point.Y < screen.Y + screen.Height)
                return screen;
        }

        foreach (var screen in screens)
        {
            if (screen.IsPrimary)
                return screen;
        }

        return screens.Count == 0 ? null : screens[0];
    }
}
