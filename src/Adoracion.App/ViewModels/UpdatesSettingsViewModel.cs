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
using System.Reflection;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.Core.Localization;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Updates;

namespace Adoracion.App.ViewModels;

/// <summary>
/// The updates page. Check compares versions. Install runs only when the operator asks, and only on Windows.
/// </summary>
public partial class UpdatesSettingsViewModel : ObservableObject, IDisposable
{
    private readonly UpdateCheck _check;
    private readonly UpdateChannel _channel;
    private readonly IUpdateInstaller? _installer;
    private readonly IUiScheduler _ui;
    private readonly Version _local;
    private readonly Translations? _translations;
    private readonly LanguageWatch _languageWatch;
    private ShownStatus _shown = ShownStatus.Empty;
    private string _foundTag = string.Empty;
    private int? _downloadPercent;
    private Uri? _package;

    /// <summary>
    /// Creates the page. The version is the application assembly version when none is given.
    /// </summary>
    /// <param name="check">Compares the running version with the latest release. It does not install.</param>
    /// <param name="channel">Windows may install. Linux and Flatpak only report a newer tag.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    /// <param name="local">The running version. Null uses the application assembly.</param>
    /// <param name="installer">The Windows installer. Null hides the install button.</param>
    /// <param name="ui">Posts download progress onto the operator thread. Tests omit it and the report runs inline.</param>
    public UpdatesSettingsViewModel(
        UpdateCheck check,
        UpdateChannel channel,
        Translations? translations = null,
        Version? local = null,
        IUpdateInstaller? installer = null,
        IUiScheduler? ui = null)
    {
        _check = check;
        _channel = channel;
        _installer = installer;
        _ui = ui ?? new ImmediateScheduler();
        _local = local ?? AssemblyVersion();
        _translations = translations;
        StatusText = string.Empty;
        _languageWatch = new LanguageWatch(_translations, RefreshLabels);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Text("Section_Updates_Title", "Check for Updates");

    /// <summary>Gets the line under the title.</summary>
    public string Description => Text("Section_Updates_Description", "Keep Adoracion up to date with the latest features.");

    /// <summary>Gets the check button text.</summary>
    public string CheckText => Text("Button_CheckUpdates", "Check for Updates");

    /// <summary>Gets the install button text.</summary>
    public string InstallText => Text("Button_InstallUpdate", "Install update");

    /// <summary>Gets the line that says Flatpak installs the update.</summary>
    public string FlatpakText => Text("Status_FlatpakInstall", "Flatpak installs this update.");

    /// <summary>Gets or sets the status under the buttons.</summary>
    [ObservableProperty]
    private string _statusText;

    /// <summary>Gets whether the status line is shown.</summary>
    public bool ShowStatus => !string.IsNullOrEmpty(StatusText);

    partial void OnStatusTextChanged(string value) => OnPropertyChanged(nameof(ShowStatus));

    /// <summary>Gets or sets whether the install button is shown. Linux and Flatpak leave this false.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _showInstall;

    /// <summary>Gets or sets whether the Flatpak install line is shown.</summary>
    [ObservableProperty]
    private bool _showFlatpakNote;

    /// <summary>Gets or sets whether the release link is shown.</summary>
    [ObservableProperty]
    private bool _showReleaseLink;

    /// <summary>Gets or sets the release page for the newer tag.</summary>
    [ObservableProperty]
    private Uri? _releaseAddress;

    /// <summary>Gets or sets the release link text. This is the tag.</summary>
    [ObservableProperty]
    private string _releaseLinkText = string.Empty;

    /// <summary>Gets or sets whether the download progress is shown.</summary>
    [ObservableProperty]
    private bool _showProgress;

    /// <summary>Gets or sets the download percentage, from 0 to 100.</summary>
    [ObservableProperty]
    private double _progress;

    /// <summary>Gets or sets the download line, including the percentage.</summary>
    [ObservableProperty]
    private string _progressText = string.Empty;

    /// <summary>Gets or sets whether a check or an install is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isBusy;

    /// <summary>
    /// Compares the running version with the latest release. This does not download.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        IsBusy = true;
        ShowInstall = false;
        ShowReleaseLink = false;
        ShowFlatpakNote = false;
        ShowProgress = false;
        _package = null;
        ApplyStatus(ShownStatus.Checking);
        try
        {
            var report = await _check.CheckAsync(_local, _channel).ConfigureAwait(true);
            if (!report.IsUpdate || string.IsNullOrEmpty(report.Tag))
            {
                ApplyStatus(ShownStatus.None);
                return;
            }

            ApplyStatus(ShownStatus.Found, report.Tag);
            _package = report.Package;
            ShowInstall = report.CanApply && _installer is not null;
            if (_channel == UpdateChannel.Flatpak)
                ShowFlatpakNote = true;
            if (_channel != UpdateChannel.Windows)
            {
                ReleaseLinkText = report.Tag;
                ReleaseAddress = ReleaseCatalog.Page(report.Tag);
                ShowReleaseLink = true;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Downloads and installs the zip from the last check. Windows is the only channel that shows this command.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        if (_installer is null || _package is null)
            return;

        IsBusy = true;
        ShowProgress = true;
        Progress = 0;
        ShowDownload(null);
        try
        {
            // Progress<T> posts when a sync context exists, so the percentage would still be 0 when the installer returns.
            var progress = new DirectProgress(value => _ui.Post(() =>
            {
                Progress = value;
                ShowDownload(value);
                if (value >= 100)
                    ApplyStatus(ShownStatus.Installing);
            }));
            await _installer.InstallAsync(_package, progress).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCheck() => !IsBusy;

    private bool CanInstall() => ShowInstall && !IsBusy;

    /// <summary>
    /// Stops listening for language changes.
    /// </summary>
    public void Dispose() => _languageWatch.Dispose();

    private void RefreshLabels()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(CheckText));
        OnPropertyChanged(nameof(InstallText));
        OnPropertyChanged(nameof(FlatpakText));
        if (_shown != ShownStatus.Empty)
            ApplyStatus(_shown);
        if (ShowProgress)
            ShowDownload(_downloadPercent);
    }

    private void ApplyStatus(ShownStatus shown, string? tag = null)
    {
        _shown = shown;
        if (tag is not null)
            _foundTag = tag;

        StatusText = shown switch
        {
            ShownStatus.Checking => Text("Status_CheckingUpdates", "Checking for updates..."),
            ShownStatus.None => Text("Status_NoUpdate", "No new version available."),
            ShownStatus.Found => string.Format(Text("Status_UpdateAvailable", "New version {0} is available."), _foundTag),
            ShownStatus.Installing => Text("Status_InstallingUpdate", "Installing update and restarting..."),
            _ => string.Empty
        };
    }

    private void ShowDownload(int? percent)
    {
        _downloadPercent = percent;
        var word = Text("Status_Downloading", "Downloading");
        ProgressText = percent is null ? word : $"{word} {percent.Value}%";
    }

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

    private enum ShownStatus
    {
        Empty,
        Checking,
        None,
        Found,
        Installing
    }

    private static Version AssemblyVersion() =>
        typeof(UpdatesSettingsViewModel).Assembly.GetName().Version ?? new Version(0, 0);

    private sealed class DirectProgress : IProgress<int>
    {
        private readonly Action<int> _report;

        public DirectProgress(Action<int> report) => _report = report;

        public void Report(int value) => _report(value);
    }
}
