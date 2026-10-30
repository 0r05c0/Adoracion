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
using System.IO;
using Adoracion.Core.Settings;

namespace Adoracion.Core.Media;

/// <summary>
/// Chooses the native engine unless the saved choice is LibVLC and LibVLC is available.
/// </summary>
public sealed class EngineChoice
{
    /// <summary>
    /// Gets the stored value for the native engine.
    /// </summary>
    public const string NativeSetting = "Native";

    /// <summary>
    /// Gets the stored value for LibVLC.
    /// </summary>
    public const string LibVlcSetting = "LibVLC";

    /// <summary>
    /// Gets the message shown when the active engine cannot play a file.
    /// </summary>
    public const string TryLibVlcMessage = "This file is not supported by the native engine. Try the LibVLC engine.";

    private readonly ISettingsStore _settings;

    /// <summary>
    /// Reads the saved engine and the availability probe.
    /// </summary>
    /// <param name="settings">The settings store. The saved value is not rewritten.</param>
    /// <param name="availability">Whether LibVLC can start.</param>
    public EngineChoice(ISettingsStore settings, IEngineAvailability availability)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ArgumentNullException.ThrowIfNull(availability);

        var saved = _settings.GetSetting(SettingKeys.MediaEngine, NativeSetting);
        OfferLibVlc = availability.IsLibVlcAvailable;
        var wantsLibVlc = string.Equals(saved, LibVlcSetting, StringComparison.Ordinal);
        Active = wantsLibVlc && OfferLibVlc ? MediaEngineKind.LibVlc : MediaEngineKind.Native;
    }

    /// <summary>
    /// Gets the engine that will play. A missing LibVLC falls back to native.
    /// </summary>
    public MediaEngineKind Active { get; }

    /// <summary>
    /// Gets whether the operator can choose LibVLC.
    /// </summary>
    public bool OfferLibVlc { get; }

    /// <summary>
    /// Gets the value still stored for the engine. Fallback does not change it.
    /// </summary>
    public string Saved => _settings.GetSetting(SettingKeys.MediaEngine, NativeSetting);

    /// <summary>
    /// Returns the LibVLC suggestion when <paramref name="path"/> is media the active engine does not list.
    /// </summary>
    /// <param name="path">The file the operator chose.</param>
    /// <param name="supportedByActiveEngine">Extensions the active engine plays, including the leading dot.</param>
    /// <returns>The suggestion, or null when the extension is supported or unknown.</returns>
    public string? UnsupportedMessage(string? path, IReadOnlyCollection<string> supportedByActiveEngine)
    {
        ArgumentNullException.ThrowIfNull(supportedByActiveEngine);
        var extension = Path.GetExtension(path ?? string.Empty);
        if (extension.Length == 0)
            return null;
        if (Contains(supportedByActiveEngine, extension))
            return null;
        if (MediaClassifier.DetermineMediaType(path) == MediaType.Unknown)
            return null;

        return TryLibVlcMessage;
    }

    private static bool Contains(IReadOnlyCollection<string> extensions, string extension)
    {
        foreach (var candidate in extensions)
        {
            if (string.Equals(candidate, extension, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
