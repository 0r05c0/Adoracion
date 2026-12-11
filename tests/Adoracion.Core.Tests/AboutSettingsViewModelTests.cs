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
using System.Linq;
using Adoracion.App.ViewModels;
using Adoracion.Core.Localization;
using Adoracion.Core.Settings;
using Adoracion.Core.Tests.Fakes;
using Adoracion.Infrastructure.Localization;

namespace Adoracion.Core.Tests;

/// <summary>
/// The about page copies the WPF card: name, version, description, and the four resource links.
/// </summary>
public class AboutSettingsViewModelTests
{
    /// <summary>Gets the Spanish description from the WPF language file.</summary>
    private const string SpanishDescription =
        "Adoración es un reproductor multimedia de código abierto diseñado para proyección de música de alabanzas y contenido multimedia. Creado con amor para la comunidad cristiana. Este programa es software libre y se distribuye bajo la Licencia Pública General GNU, versión 3. Puedes usar y distribuir Adoración libremente para cualquier propósito sin restricciones.";

    /// <summary>
    /// English fallbacks name the app, append the version, and keep the WPF link order.
    /// </summary>
    [Fact]
    public void English_card_uses_the_v1_text_and_links()
    {
        var page = new AboutSettingsViewModel(version: "2.4.0");

        Assert.Equal("About", page.Title);
        Assert.Equal("Adoracion", page.AppName);
        Assert.Equal("Version 2.4.0", page.VersionText);
        Assert.Equal(AboutSettingsViewModel.DefaultDescription, page.Description);
        Assert.Equal("Resources", page.ResourcesLabel);
        Assert.Equal(
            new[]
            {
                ("Official Website", AboutSettingsViewModel.WebsiteAddress),
                ("Release Notes", AboutSettingsViewModel.ReleaseNotesAddress),
                ("Support", AboutSettingsViewModel.SupportAddress),
                ("License", AboutSettingsViewModel.LicenseAddress)
            },
            page.Links.Select(link => (link.Label, link.Address.AbsoluteUri)).ToArray());
    }

    /// <summary>
    /// A missing version uses the application assembly version. An empty version does the same.
    /// </summary>
    [Fact]
    public void Missing_version_uses_the_application_assembly()
    {
        var number = typeof(AboutSettingsViewModel).Assembly.GetName().Version!.ToString();

        Assert.Equal($"Version {number}", new AboutSettingsViewModel().VersionText);
        Assert.Equal($"Version {number}", new AboutSettingsViewModel(version: " ").VersionText);
    }

    /// <summary>
    /// Spanish labels replace the English fallbacks, including the version word.
    /// </summary>
    [Fact]
    public void Spanish_labels_replace_the_fallbacks()
    {
        var settings = new FakeSettingsStore();
        settings.SetSetting(SettingKeys.Language, "es");
        var page = new AboutSettingsViewModel(new Translations(settings, SpanishCatalog()), "1.2.3");

        Assert.Equal("Acerca de", page.Title);
        Assert.Equal("Versión 1.2.3", page.VersionText);
        Assert.Equal(SpanishDescription, page.Description);
        Assert.Equal("Recursos", page.ResourcesLabel);
        Assert.Equal("Sitio Web Oficial", page.Links[0].Label);
        Assert.Equal("Notas de la Versión", page.Links[1].Label);
        Assert.Equal("Soporte", page.Links[2].Label);
        Assert.Equal("Licencia", page.Links[3].Label);
    }

    /// <summary>
    /// The shipped language file carries the WPF about strings in English and Spanish.
    /// </summary>
    [Fact]
    public void Shipped_catalog_has_the_v1_about_strings()
    {
        var catalog = LanguageCatalogLoader.Load(Path.Combine(RepositoryRoot(), "resources", "Languages.json"));
        var english = new Translations(new FakeSettingsStore(), catalog);
        var spanishSettings = new FakeSettingsStore();
        spanishSettings.SetSetting(SettingKeys.Language, "es");
        var spanish = new Translations(spanishSettings, catalog);

        Assert.Equal("About", english.GetString("Section_About_Title", "missing"));
        Assert.Equal(AboutSettingsViewModel.DefaultDescription, english.GetString("Label_AppDescription", "missing"));
        Assert.Equal("Acerca de", spanish.GetString("Section_About_Title", "missing"));
        Assert.Equal(SpanishDescription, spanish.GetString("Label_AppDescription", "missing"));
        Assert.Equal("Sitio Web Oficial", spanish.GetString("Link_OfficialWebsite", "missing"));
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> SpanishCatalog() =>
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string>
            {
                ["Section_About_Title"] = "Acerca de",
                ["Label_VersionInfo"] = "Versión",
                ["Label_AppDescription"] = SpanishDescription,
                ["Label_Resources"] = "Recursos",
                ["Link_OfficialWebsite"] = "Sitio Web Oficial",
                ["Link_ReleaseNotes"] = "Notas de la Versión",
                ["Link_Support"] = "Soporte",
                ["Link_License"] = "Licencia"
            }
        };

    private static string RepositoryRoot()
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
}
