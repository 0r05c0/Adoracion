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
using System.Reflection;
using Adoracion.Core.Localization;

namespace Adoracion.App.ViewModels;

/// <summary>
/// One resource link on the about page.
/// </summary>
public sealed class AboutLink
{
    /// <summary>
    /// Creates a link.
    /// </summary>
    /// <param name="label">The text the operator sees.</param>
    /// <param name="address">The address the link opens.</param>
    public AboutLink(string label, string address)
    {
        Label = label;
        Address = new Uri(address);
    }

    /// <summary>Gets the link text.</summary>
    public string Label { get; }

    /// <summary>Gets the address the link opens.</summary>
    public Uri Address { get; }
}

/// <summary>
/// The about card from the WPF settings window: name, version, description, and the four resource links.
/// </summary>
public sealed class AboutSettingsViewModel
{
    /// <summary>Gets the official site.</summary>
    public const string WebsiteAddress = "https://0r05c0.github.io/Adoracion/";

    /// <summary>Gets the release notes.</summary>
    public const string ReleaseNotesAddress = "https://github.com/0r05c0/Adoracion#notes";

    /// <summary>Gets the issue tracker.</summary>
    public const string SupportAddress = "https://github.com/0r05c0/Adoracion/issues";

    /// <summary>Gets the license page.</summary>
    public const string LicenseAddress = "https://github.com/0r05c0/Adoracion?tab=License-1-ov-file";

    /// <summary>Gets the English description shipped in the WPF language file.</summary>
    public const string DefaultDescription =
        "Adoracion is an open source Multimedia player designed for worship music presentations and multi-screen multimedia. Built with love for the Christian community. This program is free software and is distributed under the GNU General Public License, version 3. You are free to use and distribute Adoracion for any purpose without any restrictions.";

    /// <summary>
    /// Creates the page. The version is the application assembly version when none is given.
    /// </summary>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    /// <param name="version">The version number after the version label. Null uses the application assembly.</param>
    public AboutSettingsViewModel(Translations? translations = null, string? version = null)
    {
        Title = Text(translations, "Section_About_Title", "About");
        AppName = Text(translations, "Label_AppName", "Adoracion");
        var number = string.IsNullOrWhiteSpace(version) ? AssemblyVersion() : version;
        var versionLabel = Text(translations, "Label_VersionInfo", "Version");
        VersionText = string.IsNullOrWhiteSpace(number) ? versionLabel : $"{versionLabel} {number}";
        Description = Text(translations, "Label_AppDescription", DefaultDescription);
        ResourcesLabel = Text(translations, "Label_Resources", "Resources");
        Links = new[]
        {
            new AboutLink(Text(translations, "Link_OfficialWebsite", "Official Website"), WebsiteAddress),
            new AboutLink(Text(translations, "Link_ReleaseNotes", "Release Notes"), ReleaseNotesAddress),
            new AboutLink(Text(translations, "Link_Support", "Support"), SupportAddress),
            new AboutLink(Text(translations, "Link_License", "License"), LicenseAddress)
        };
    }

    /// <summary>Gets the page title.</summary>
    public string Title { get; }

    /// <summary>Gets the application name.</summary>
    public string AppName { get; }

    /// <summary>Gets the version line, the translated label plus the version number.</summary>
    public string VersionText { get; }

    /// <summary>Gets the description under the name.</summary>
    public string Description { get; }

    /// <summary>Gets the heading above the links.</summary>
    public string ResourcesLabel { get; }

    /// <summary>Gets the resource links in display order.</summary>
    public IReadOnlyList<AboutLink> Links { get; }

    private static string Text(Translations? translations, string key, string fallback) =>
        translations?.GetString(key, fallback) ?? fallback;

    private static string AssemblyVersion()
    {
        var version = typeof(AboutSettingsViewModel).Assembly.GetName().Version;
        return version is null ? string.Empty : version.ToString();
    }
}
