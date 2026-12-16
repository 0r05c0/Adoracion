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
using System.Collections.Specialized;
using System.ComponentModel;
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Shell;

namespace Adoracion.App.Services;

/// <summary>
/// Keeps the thumbnail buttons aligned with the operator transport. A click runs that transport command.
/// </summary>
public sealed class MediaThumbnailToolbar
{
    private readonly PlayerViewModel _player;
    private readonly PlaylistViewModel _playlist;
    private readonly IThumbnailToolbarService _toolbar;
    private readonly Translations? _translations;
    private bool _closed;

    /// <summary>
    /// Watches <paramref name="player"/> and <paramref name="playlist"/> and publishes their buttons.
    /// </summary>
    /// <param name="player">The operator transport. This is the window's view model, not a second resolve.</param>
    /// <param name="playlist">The operator playlist.</param>
    /// <param name="toolbar">The thumbnail port.</param>
    /// <param name="translations">Tooltip text. A missing catalog uses the English fallback.</param>
    public MediaThumbnailToolbar(
        PlayerViewModel player,
        PlaylistViewModel playlist,
        IThumbnailToolbarService toolbar,
        Translations? translations = null)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _toolbar = toolbar ?? throw new ArgumentNullException(nameof(toolbar));
        _translations = translations;
        _player.PropertyChanged += OnPlayerChanged;
        _playlist.PropertyChanged += OnPlaylistChanged;
        _playlist.Items.CollectionChanged += OnItemsChanged;
        _toolbar.ButtonClicked += OnClicked;
        if (_translations is not null)
            _translations.LanguageChanged += OnLanguageChanged;
        Publish();
    }

    /// <summary>
    /// Hides the toolbar. The composition root calls this when the operator window closes.
    /// </summary>
    public void Close()
    {
        if (_closed)
            return;

        _closed = true;
        _player.PropertyChanged -= OnPlayerChanged;
        _playlist.PropertyChanged -= OnPlaylistChanged;
        _playlist.Items.CollectionChanged -= OnItemsChanged;
        _toolbar.ButtonClicked -= OnClicked;
        if (_translations is not null)
            _translations.LanguageChanged -= OnLanguageChanged;
        _toolbar.ClearButtons();
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsPlaying))
            Publish();
    }

    private void OnPlaylistChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistViewModel.IsEmpty))
            Publish();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Publish();

    private void OnLanguageChanged(object? sender, EventArgs e) => Publish();

    private void OnClicked(object? sender, ThumbnailButtonId id)
    {
        switch (id)
        {
            case ThumbnailButtonId.Previous:
                _playlist.PlayPreviousCommand.Execute(null);
                break;
            case ThumbnailButtonId.PlayPause:
                _player.TogglePlayPauseCommand.Execute(null);
                break;
            case ThumbnailButtonId.Stop:
                _player.StopCommand.Execute(null);
                break;
            case ThumbnailButtonId.Next:
                _playlist.PlayNextCommand.Execute(null);
                break;
        }
    }

    private void Publish()
    {
        if (_closed)
            return;

        var playing = _player.IsPlaying;
        var empty = _playlist.Items.Count == 0;
        var playIcon = playing ? ThumbnailIconKind.Pause : ThumbnailIconKind.Play;
        var playKey = playing ? "Tooltip_TaskbarPause" : "Tooltip_TaskbarPlay";
        var playFallback = playing ? "Pause" : "Play";
        _toolbar.SetButtons(
        [
            Button(ThumbnailButtonId.Previous, ThumbnailIconKind.Previous, "Tooltip_TaskbarPrevious", "Previous", !empty),
            Button(ThumbnailButtonId.PlayPause, playIcon, playKey, playFallback, !empty),
            Button(ThumbnailButtonId.Stop, ThumbnailIconKind.Stop, "Tooltip_TaskbarStop", "Stop", playing || IsHoldingImage()),
            Button(ThumbnailButtonId.Next, ThumbnailIconKind.Next, "Tooltip_TaskbarNext", "Next", !empty)
        ]);
    }

    private ThumbnailButton Button(
        ThumbnailButtonId id,
        ThumbnailIconKind icon,
        string key,
        string fallback,
        bool enabled) =>
        new(id, Text(key, fallback), icon, enabled);

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private bool IsHoldingImage()
    {
        foreach (var item in _playlist.Items)
        {
            if (!item.IsCurrent || item.IsMissing)
                continue;

            if (item.IsImage || MediaClassifier.IsImageFile(item.Path))
                return true;
        }

        return false;
    }
}
