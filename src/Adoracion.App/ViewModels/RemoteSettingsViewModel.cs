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
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Adoracion.App.Services;
using Adoracion.Core.Localization;
using Adoracion.Core.Remote;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;

namespace Adoracion.App.ViewModels;

/// <summary>
/// The Remote Control page. The switch is off until the operator turns it on, or a saved "on" is applied when the operator window opens.
/// The splash does not listen. The token is not stored.
/// </summary>
public sealed partial class RemoteSettingsViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsStore _settings;
    private readonly IRemoteControlHost _host;
    private readonly IWirelessLink _link;
    private readonly IWirelessAccessPoint _accessPoint;
    private readonly IRemoteMdns _mdns;
    private readonly IUiScheduler _ui;
    private readonly Func<DateTime> _utcNow;
    private readonly Translations? _translations;
    private readonly LanguageWatch _languageWatch;
    private Timer? _pairTimer;
    private DateTime _pairPinExpiresUtc;
    private bool _enabled;
    private bool _mdnsEnabled;
    private bool _accessPointEnabled;
    private bool _listening;
    private string _port;
    private string _token = string.Empty;
    private string? _gateway;
    private bool _disposed;
    private int _startId;

    /// <summary>
    /// Reads the saved switch and port. It does not listen. <see cref="StartSaved"/> does that when the operator window opens.
    /// </summary>
    /// <param name="settings">The settings store.</param>
    /// <param name="host">The phone host.</param>
    /// <param name="link">Station association and private addresses.</param>
    /// <param name="accessPoint">The access point. A station that is already joined does not start it.</param>
    /// <param name="translations">Page text. Tests omit it and get the English fallbacks.</param>
    /// <param name="ui">Posts the pairing countdown onto the operator thread. Tests omit it.</param>
    /// <param name="utcNow">The clock for the pairing countdown. Tests pass this.</param>
    /// <param name="mdns">Advertises <c>adoracion-remote.local</c>. Tests omit it.</param>
    public RemoteSettingsViewModel(
        ISettingsStore settings,
        IRemoteControlHost host,
        IWirelessLink link,
        IWirelessAccessPoint accessPoint,
        Translations? translations = null,
        IUiScheduler? ui = null,
        Func<DateTime>? utcNow = null,
        IRemoteMdns? mdns = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _link = link ?? throw new ArgumentNullException(nameof(link));
        _accessPoint = accessPoint ?? throw new ArgumentNullException(nameof(accessPoint));
        _mdns = mdns ?? new NullRemoteMdns();
        _translations = translations;
        _ui = ui ?? new ImmediateScheduler();
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _enabled = ReadFlag(SettingKeys.RemoteEnabled);
        _mdnsEnabled = ReadFlag(SettingKeys.RemoteMdns, defaultValue: true);
        _settings.SetSetting(SettingKeys.RemoteMdns, _mdnsEnabled ? "true" : "false");
        _accessPointEnabled = ReadFlag(SettingKeys.RemoteAccessPoint);
        _port = RemoteCode.PortOrDefault(_settings.GetSetting(SettingKeys.RemotePort, "")).ToString();
        _settings.SetSetting(SettingKeys.RemotePort, _port);
        PublishPageText();
        _languageWatch = new LanguageWatch(_translations, OnLanguageChanged);
    }

    /// <summary>Gets the page title.</summary>
    public string Title => Text("Section_Remote_Title", "Remote Control");

    /// <summary>Gets the page description.</summary>
    public string Description => Text("Section_Remote_Description", "Start a page on this network for a phone browser.");

    /// <summary>Gets the switch label.</summary>
    public string SwitchLabel => Text("Label_RemoteSwitch", "Remote Control");

    /// <summary>Gets the port label.</summary>
    public string PortLabel => Text("Label_RemotePort", "Port");

    /// <summary>Gets the mDNS switch label.</summary>
    public string MdnsLabel => Text("Label_RemoteMdns", "Use adoracion-remote.local");

    /// <summary>Gets the access-point switch label.</summary>
    public string AccessPointLabel => Text("Label_RemoteAccessPoint", "Create Wi-Fi connection");

    /// <summary>Gets the Wi-Fi Direct column heading.</summary>
    public string WifiDirectTitle => Text("Label_RemoteWifiDirect", "Wi-Fi Direct");

    /// <summary>Gets the control-connection column heading.</summary>
    public string ControlConnectionTitle => Text("Label_RemoteControlConnection", "Control connection");

    /// <summary>Gets the notice shown when no network is connected and Wi-Fi Direct is off.</summary>
    public string NoNetworkNotice => Text("Label_RemoteNoNetwork", "Connect to a network or create a Wi-Fi Direct connection.");

    /// <summary>Gets whether the Wi-Fi Direct column is shown (when no Ethernet or Wi-Fi is connected, or while Wi-Fi Direct is active).</summary>
    public bool ShowAccessPointOption => ShowWifi || (!_link.IsStationAssociated && !_link.IsEthernetConnected);

    /// <summary>Gets whether the control-connection controls are enabled (a network is connected or Wi-Fi Direct is enabled).</summary>
    public bool CanUseRemoteControl => _link.IsStationAssociated || _link.IsEthernetConnected || _accessPointEnabled;

    /// <summary>Gets whether the no-network notice is shown.</summary>
    public bool ShowNoNetworkNotice => !CanUseRemoteControl;

    /// <summary>Gets the address label.</summary>
    public string AddressLabel => Text("Label_RemoteAddress", "Address");

    /// <summary>Gets the network-name label.</summary>
    public string SsidLabel => Text("Label_RemoteSsid", "Network name");

    /// <summary>Gets the passphrase label.</summary>
    public string PassphraseLabel => Text("Label_RemotePassphrase", "Passphrase");

    /// <summary>Gets the pairing-PIN button label.</summary>
    public string PairPinButtonLabel => Text("Label_RemotePairPin", "Create pairing code");

    /// <summary>Gets the pairing-PIN heading.</summary>
    public string PairPinLabel => Text("Label_RemotePairPinValue", "Pairing code");

    /// <summary>
    /// Gets or sets whether the phone page is on. Off leaves nothing listening.
    /// A failed bind turns the switch off, stores that, and does not throw.
    /// </summary>
    public bool IsEnabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;

            if (value)
            {
                _enabled = true;
                _settings.SetSetting(SettingKeys.RemoteEnabled, "true");
                OnPropertyChanged();
                BeginStart(failed =>
                {
                    if (!failed)
                        return;

                    _enabled = false;
                    _settings.SetSetting(SettingKeys.RemoteEnabled, "false");
                    OnPropertyChanged();
                });
                return;
            }
            else
            {
                _enabled = false;
                Shutdown();
                HostError = null;
                AccessPointError = null;
            }

            _settings.SetSetting(SettingKeys.RemoteEnabled, _enabled ? "true" : "false");
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets whether the page QR prefers <c>adoracion-remote.local</c>.
    /// A missing setting is on. Turning it off while listening keeps the HTTP host and uses an IP in the QR.
    /// </summary>
    public bool IsMdnsEnabled
    {
        get => _mdnsEnabled;
        set
        {
            if (_mdnsEnabled == value)
                return;

            _mdnsEnabled = value;
            _settings.SetSetting(SettingKeys.RemoteMdns, _mdnsEnabled ? "true" : "false");
            OnPropertyChanged();
            if (_listening)
                PublishAddresses();
        }
    }

    /// <summary>
    /// Gets or sets whether to create a temporary Wi-Fi access point when no Ethernet or Wi-Fi network is connected.
    /// Off by default. Changing it while listening restarts the host to start or stop the access point.
    /// </summary>
    public bool IsAccessPointEnabled
    {
        get => _accessPointEnabled;
        set
        {
            if (_accessPointEnabled == value)
                return;

            _accessPointEnabled = value;
            _settings.SetSetting(SettingKeys.RemoteAccessPoint, _accessPointEnabled ? "true" : "false");
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanUseRemoteControl));
            OnPropertyChanged(nameof(ShowNoNetworkNotice));
            OnPropertyChanged(nameof(ShowAddress));
            OnPropertyChanged(nameof(ShowQr));
            if (_listening || _enabled)
                RestartIfListening();
        }
    }

    /// <summary>
    /// Gets or sets the listen port. A value outside 1–65535 is left unchanged.
    /// Changing it while the switch is on restarts the listener and replaces the token.
    /// </summary>
    public string Port
    {
        get => _port;
        set
        {
            var parsed = RemoteCode.PortOrDefault(value);
            var text = parsed.ToString();
            if (!int.TryParse(value, out var typed) || typed != parsed)
            {
                OnPropertyChanged();
                return;
            }

            if (text == _port)
                return;

            _port = text;
            _settings.SetSetting(SettingKeys.RemotePort, _port);
            OnPropertyChanged();
            if (_listening || _enabled)
                RestartIfListening();
        }
    }

    /// <summary>Gets the addresses a phone can open, one <c>host:port</c> on each line.</summary>
    [ObservableProperty]
    private string _addressText = string.Empty;

    /// <summary>Gets the URL encoded in the page QR, including the token for the first scan.</summary>
    [ObservableProperty]
    private string _urlText = string.Empty;

    /// <summary>Gets the short pairing PIN. Empty when none is active. It is not stored.</summary>
    [ObservableProperty]
    private string _pairPinText = string.Empty;

    /// <summary>Gets the seconds left on the pairing PIN.</summary>
    [ObservableProperty]
    private int _pairPinSecondsLeft;

    /// <summary>Gets the Wi-Fi QR text. Null when the access point is down.</summary>
    [ObservableProperty]
    private string? _wifiPayload;

    /// <summary>Gets the page QR. Null while the switch is off.</summary>
    [ObservableProperty]
    private byte[]? _qrPng;

    /// <summary>Gets the Wi-Fi QR. Null when this computer is joined to a network.</summary>
    [ObservableProperty]
    private byte[]? _wifiQrPng;

    /// <summary>Gets the access-point name. Empty when the access point is down.</summary>
    [ObservableProperty]
    private string _ssidText = string.Empty;

    /// <summary>Gets the access-point passphrase. Empty when the access point is down. It is not logged.</summary>
    [ObservableProperty]
    private string _passphraseText = string.Empty;

    /// <summary>Gets the bind error. Null when the host is listening or the switch is off.</summary>
    [ObservableProperty]
    private string? _hostError;

    /// <summary>Gets the access-point error. An ethernet address still shows beside it.</summary>
    [ObservableProperty]
    private string? _accessPointError;

    /// <summary>Gets the captive-portal note. Empty when port 80 is listening or the access point is down.</summary>
    [ObservableProperty]
    private string _captiveText = string.Empty;

    /// <summary>Gets whether the address card is shown.</summary>
    public bool ShowAddress => CanUseRemoteControl && AddressText.Length > 0;

    /// <summary>Gets whether the page QR is shown.</summary>
    public bool ShowQr => CanUseRemoteControl && QrPng is { Length: > 0 };

    /// <summary>Gets whether a pairing PIN is shown.</summary>
    public bool ShowPairPin => PairPinText.Length > 0;

    /// <summary>Gets the pairing countdown text.</summary>
    public string PairPinExpiresText =>
        Text("Label_RemotePairPinExpires", "Expires in {0}s").Replace("{0}", PairPinSecondsLeft.ToString(), StringComparison.Ordinal);

    /// <summary>Gets whether the Wi-Fi card is shown.</summary>
    public bool ShowWifi => WifiQrPng is { Length: > 0 };

    /// <summary>Gets whether the passphrase is shown.</summary>
    public bool ShowPassphrase => PassphraseText.Length > 0;

    /// <summary>Gets whether the bind error is shown.</summary>
    public bool ShowHostError => !string.IsNullOrEmpty(HostError);

    /// <summary>Gets whether the access-point error is shown.</summary>
    public bool ShowAccessPointError => !string.IsNullOrEmpty(AccessPointError);

    /// <summary>Gets whether the captive-portal note is shown.</summary>
    public bool ShowCaptive => CaptiveText.Length > 0;

    /// <summary>
    /// Starts the host when the saved switch is on. The operator window calls this when it opens.
    /// </summary>
    public void StartSaved()
    {
        if (!_enabled || _listening || _disposed)
            return;

        BeginStart(failed =>
        {
            if (!failed)
                return;

            _enabled = false;
            _settings.SetSetting(SettingKeys.RemoteEnabled, "false");
            OnPropertyChanged(nameof(IsEnabled));
        });
    }

    /// <summary>
    /// Stops the host and the access point. The saved switch stays, so the next start listens again.
    /// The operator window and process exit call this.
    /// </summary>
    public void Stop() => Shutdown();

    /// <summary>
    /// Stops the host. Closing the settings window does not call this. The operator window does.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _languageWatch.Dispose();
        StopPairPinTimer();
        Shutdown();
    }

    /// <summary>
    /// Mints a 6-digit pairing PIN that stays valid for thirty seconds.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCreatePairPin))]
    private void CreatePairPin()
    {
        if (!_listening || _disposed)
            return;

        var pin = _host.BeginPairPin();
        if (pin.Length == 0)
            return;

        PairPinText = FormatPairPin(pin);
        _pairPinExpiresUtc = _utcNow().Add(RemoteCode.PairPinLifetime);
        TickPairPin();
        StopPairPinTimer();
        _pairTimer = new Timer(_ => _ui.Post(TickPairPin), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private bool CanCreatePairPin() => _listening && !_disposed;

    partial void OnAddressTextChanged(string value) => OnPropertyChanged(nameof(ShowAddress));

    partial void OnQrPngChanged(byte[]? value)
    {
        OnPropertyChanged(nameof(ShowQr));
        CreatePairPinCommand.NotifyCanExecuteChanged();
    }

    partial void OnPairPinTextChanged(string value)
    {
        OnPropertyChanged(nameof(ShowPairPin));
        OnPropertyChanged(nameof(PairPinExpiresText));
    }

    partial void OnPairPinSecondsLeftChanged(int value) => OnPropertyChanged(nameof(PairPinExpiresText));

    partial void OnWifiQrPngChanged(byte[]? value)
    {
        OnPropertyChanged(nameof(ShowWifi));
        OnPropertyChanged(nameof(ShowAccessPointOption));
    }

    partial void OnPassphraseTextChanged(string value) => OnPropertyChanged(nameof(ShowPassphrase));

    partial void OnHostErrorChanged(string? value) => OnPropertyChanged(nameof(ShowHostError));

    partial void OnAccessPointErrorChanged(string? value) => OnPropertyChanged(nameof(ShowAccessPointError));

    partial void OnCaptiveTextChanged(string value) => OnPropertyChanged(nameof(ShowCaptive));

    private void RestartIfListening()
    {
        BeginStart(failed =>
        {
            if (!failed)
                return;

            _enabled = false;
            _settings.SetSetting(SettingKeys.RemoteEnabled, "false");
            OnPropertyChanged(nameof(IsEnabled));
        });
    }

    private void BeginStart(Action<bool> finished)
    {
        var startId = Interlocked.Increment(ref _startId);
        Shutdown(keepStartId: true);
        if (_disposed)
        {
            finished(true);
            return;
        }

        PublishPageText();
        OnPropertyChanged(nameof(ShowAccessPointOption));
        OnPropertyChanged(nameof(CanUseRemoteControl));
        OnPropertyChanged(nameof(ShowNoNetworkNotice));
        OnPropertyChanged(nameof(ShowAddress));
        OnPropertyChanged(nameof(ShowQr));

        if (_accessPointEnabled && !_link.IsStationAssociated && !_link.IsEthernetConnected)
        {
            // Wi-Fi Direct can wait several seconds. That wait stays off the operator thread so video can still paint.
            _ = Task.Run(() =>
            {
                WirelessStart point;
                try
                {
                    point = _accessPoint.Start();
                }
                catch (Exception)
                {
                    point = WirelessStart.Failed("The access point did not start.");
                }

                _ui.Post(() =>
                {
                    if (startId != _startId || _disposed)
                    {
                        try { _accessPoint.Stop(); } catch (Exception) { }
                        return;
                    }

                    finished(!FinishStart(point));
                });
            });
            return;
        }

        finished(!FinishStart(null));
    }

    private bool FinishStart(WirelessStart? started)
    {
        var port = RemoteCode.PortOrDefault(_port);
        var token = RemoteCode.Token();
        var addresses = new List<string> { "127.0.0.1" };
        foreach (var address in _link.PrivateAddresses)
        {
            if (RemoteCode.IsListenAddress(address) && !addresses.Contains(address))
                addresses.Add(address);
        }

        WirelessStart? point = started;
        if (point is not null)
        {
            if (!point.Started || string.IsNullOrEmpty(point.Gateway) || !RemoteCode.IsListenAddress(point.Gateway))
            {
                AccessPointError = point.Error ?? "The access point did not start.";
                _accessPoint.Stop();
                point = null;
            }
            else if (!addresses.Contains(point.Gateway!))
            {
                addresses.Add(point.Gateway!);
                AccessPointError = null;
            }
            else
            {
                AccessPointError = null;
            }
        }
        else
        {
            AccessPointError = null;
        }

        var result = _host.Start(port, addresses, token);
        if (!result.Listening)
        {
            HostError = string.IsNullOrEmpty(result.Error) ? "The remote could not listen." : result.Error;
            _accessPoint.Stop();
            ClearPresentation();
            _listening = false;
            return false;
        }

        HostError = null;
        _listening = true;
        _token = token;
        _gateway = point?.Gateway;
        CreatePairPinCommand.NotifyCanExecuteChanged();
        if (point is not null)
        {
            SsidText = point.Ssid;
            PassphraseText = point.Passphrase;
            WifiPayload = RemoteCode.WifiPayload(point.Ssid, point.Passphrase);
            WifiQrPng = QrImages.Png(WifiPayload);
        }
        else
        {
            SsidText = string.Empty;
            PassphraseText = string.Empty;
            WifiPayload = null;
            WifiQrPng = null;
            CaptiveText = string.Empty;
        }

        PublishAddresses();
        return true;
    }

    private void Shutdown(bool keepStartId = false)
    {
        if (!keepStartId)
            Interlocked.Increment(ref _startId);

        _listening = false;
        _token = string.Empty;
        _gateway = null;
        CreatePairPinCommand.NotifyCanExecuteChanged();
        ClearPairPinPresentation();
        try
        {
            _host.Stop();
        }
        catch (Exception)
        {
            // A listener that is already closed stays closed.
        }

        try
        {
            _accessPoint.Stop();
        }
        catch (Exception)
        {
            // An access point that is already down stays down.
        }

        try
        {
            _mdns.Stop();
        }
        catch (Exception)
        {
            // An advertiser that is already down stays down.
        }

        ClearPresentation();
    }

    private void ClearPresentation()
    {
        AddressText = string.Empty;
        UrlText = string.Empty;
        WifiPayload = null;
        QrPng = null;
        WifiQrPng = null;
        SsidText = string.Empty;
        PassphraseText = string.Empty;
        CaptiveText = string.Empty;
        ClearPairPinPresentation();
    }

    private void PublishAddresses()
    {
        var port = RemoteCode.PortOrDefault(_port);
        if (_mdnsEnabled)
            _mdns.TryStart(port);
        else
            _mdns.Stop();

        // The QR still carries ?k= once. The phone stores it and clears it from the address bar.
        var primary = _mdnsEnabled
            ? _mdns.HostName
            : (_gateway ?? FirstPrivate() ?? "127.0.0.1");
        UrlText = "http://" + primary + ":" + port.ToString() + "/?k=" + _token;
        AddressText = AddressLines(_gateway, port, _mdnsEnabled ? _mdns.HostName : null);
        QrPng = QrImages.Png(UrlText);
        if (WifiPayload is not null)
        {
            CaptiveText = _host.TryStartCaptive(UrlText)
                ? string.Empty
                : Text("Remote_Captive", "The browser will not open by itself. Scan the page code.");
        }
    }

    private void TickPairPin()
    {
        if (_disposed || PairPinText.Length == 0)
            return;

        var left = (int)Math.Ceiling((_pairPinExpiresUtc - _utcNow()).TotalSeconds);
        if (left <= 0)
        {
            ClearPairPinPresentation();
            return;
        }

        PairPinSecondsLeft = left;
    }

    private void ClearPairPinPresentation()
    {
        StopPairPinTimer();
        _host.ClearPairPin();
        PairPinText = string.Empty;
        PairPinSecondsLeft = 0;
    }

    private void StopPairPinTimer()
    {
        _pairTimer?.Dispose();
        _pairTimer = null;
    }

    private static string FormatPairPin(string pin) =>
        pin.Length == 6 ? string.Concat(pin.AsSpan(0, 3), " ", pin.AsSpan(3)) : pin;

    private string AddressLines(string? gateway, int port, string? localName)
    {
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(localName))
            lines.Add(localName + ":" + port.ToString());

        if (!string.IsNullOrEmpty(gateway))
            lines.Add(gateway + ":" + port.ToString());

        foreach (var address in _link.PrivateAddresses)
        {
            if (!RemoteCode.IsListenAddress(address))
                continue;

            var line = address + ":" + port.ToString();
            if (!lines.Contains(line))
                lines.Add(line);
        }

        if (lines.Count == 0)
            lines.Add("127.0.0.1:" + port.ToString());

        return string.Join("\n", lines);
    }

    private string? FirstPrivate()
    {
        foreach (var address in _link.PrivateAddresses)
        {
            if (RemoteCode.IsListenAddress(address))
                return address;
        }

        return null;
    }

    private void OnLanguageChanged()
    {
        PublishPageText();
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(SwitchLabel));
        OnPropertyChanged(nameof(PortLabel));
        OnPropertyChanged(nameof(MdnsLabel));
        OnPropertyChanged(nameof(AccessPointLabel));
        OnPropertyChanged(nameof(WifiDirectTitle));
        OnPropertyChanged(nameof(ControlConnectionTitle));
        OnPropertyChanged(nameof(NoNetworkNotice));
        OnPropertyChanged(nameof(AddressLabel));
        OnPropertyChanged(nameof(SsidLabel));
        OnPropertyChanged(nameof(PassphraseLabel));
        OnPropertyChanged(nameof(PairPinButtonLabel));
        OnPropertyChanged(nameof(PairPinLabel));
        OnPropertyChanged(nameof(PairPinExpiresText));
        if (CaptiveText.Length > 0)
            CaptiveText = Text("Remote_Captive", "The browser will not open by itself. Scan the page code.");
    }

    private void PublishPageText() =>
        _host.SetPage(
            Text("Remote_UpNext", "Playlist"),
            Text("Remote_Tracks", "{0} Tracks"),
            Text("Remote_Offline", "You're offline — Reconnect"),
            Text("Remote_TokenPrompt", "Enter the pairing code from Settings"),
            Text("Remote_TokenApply", "Connect"),
            Text("Remote_TokenBad", "That code is not active. Create a new pairing code."),
            Text("Remote_ClearPlaylist", "Clear playlist"),
            Text("Remote_ClearConfirm", "Clear the playlist?"),
            Text("Remote_OpenPlaylist", "Open playlist"),
            Text("Remote_Playlists", "PLAYLISTS"));

    private bool ReadFlag(string key, bool defaultValue = false) =>
        string.Equals(
            _settings.GetSetting(key, defaultValue ? "true" : "false"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;
}
