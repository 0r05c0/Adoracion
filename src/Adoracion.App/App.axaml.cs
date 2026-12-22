using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Infrastructure.DependencyInjection;
using Avalonia.Threading;
using Adoracion.Infrastructure.Engines;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Library;
using Adoracion.Core.Favorites;
using Adoracion.Core.Playlists;
using Adoracion.Core.Displays;
using Adoracion.Core.Drives;
using Adoracion.Infrastructure.Drives;
using Adoracion.Core.Playback;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Localization;
using Adoracion.Core.Themes;
using Adoracion.Core.Media;
using Adoracion.Core.Shell;
using Adoracion.Core.Remote;
using Adoracion.Infrastructure.Settings;
using Adoracion.Infrastructure.Services;
using Adoracion.Core.Updates;
using Adoracion.Infrastructure.Updates;
using Adoracion.App.Views;
using Adoracion.App.ViewModels;
using Adoracion.App.Services;

namespace Adoracion.App
{
    public partial class App : Application
    {
        private readonly ILoggingService? _startupLog;
        private readonly LoggingSwitch? _loggingSwitch;

        /// <summary>
        /// Creates the app for the designer. Infrastructure builds its own logger.
        /// </summary>
        public App()
        {
        }

        /// <summary>
        /// Creates the app with the logger that <see cref="Program"/> started before Avalonia.
        /// </summary>
        /// <param name="startupLog">The logger used since the first line of startup.</param>
        /// <param name="loggingSwitch">The switch that <paramref name="startupLog"/> reads.</param>
        public App(ILoggingService startupLog, LoggingSwitch loggingSwitch)
        {
            _startupLog = startupLog ?? throw new ArgumentNullException(nameof(startupLog));
            _loggingSwitch = loggingSwitch ?? throw new ArgumentNullException(nameof(loggingSwitch));
        }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            // Setup DI container
            var services = new ServiceCollection();
            if (_startupLog is not null && _loggingSwitch is not null)
                services.AddAdoracionInfrastructure(_startupLog, _loggingSwitch);
            else
                services.AddAdoracionInfrastructure();
            services.AddSingleton<IFilePickerService, FilePickerService>();
            services.AddSingleton<IDialogService, AvaloniaDialogService>();
            services.AddSingleton<IPlaylistFilePrompt, AvaloniaPlaylistFilePrompt>();
            var windows = OperatingSystem.IsWindows();
            services.AddSingleton<IFileReveal>(_ => StartupSelection.Reveal(windows) == StartupSelection.Windows
                ? (IFileReveal)new WindowsFileReveal()
                : new LinuxFileReveal());
            services.AddSingleton<IThumbnailToolbarService>(_ =>
                StartupSelection.ThumbnailToolbar(windows) == StartupSelection.Windows
                    ? (IThumbnailToolbarService)new WindowsThumbnailToolbarService()
                    : new NullThumbnailToolbarService());
            var linux = OperatingSystem.IsLinux();
            services.AddSingleton<ISystemMediaService>(_ =>
                StartupSelection.SystemMedia(windows, linux) switch
                {
                    StartupSelection.Windows => new WindowsSystemMediaService(),
                    StartupSelection.Linux => new LinuxSystemMediaService(),
                    _ => new NullSystemMediaService()
                });
            var flatpak = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID"));
            services.AddSingleton<IRemoteControlHost, RemoteControlHost>();
            services.AddSingleton<IWirelessLink, NetworkWirelessLink>();
            services.AddSingleton<IRemoteMdns, RemoteMdns>();
            services.AddSingleton<IWirelessAccessPoint>(sp =>
                StartupSelection.AccessPoint(windows, linux, flatpak) switch
                {
                    StartupSelection.Windows => new WindowsWirelessAccessPoint(sp.GetService<ILoggingService>()),
                    StartupSelection.Linux => new LinuxWirelessAccessPoint(),
                    _ => new UnavailableWirelessAccessPoint()
                });
            services.AddSingleton<IDriveSource>(_ => StartupSelection.Drives(windows) == StartupSelection.Windows
                ? (IDriveSource)new WindowsDriveSource()
                : new LinuxDriveSource());
            services.AddSingleton(_ => new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()));
            services.AddTransient(provider =>
            {
                var music = MusicRoot();
                var settings = provider.GetRequiredService<ISettingsStore>();
                return new LibraryViewModel(
                    provider.GetRequiredService<IPlaybackService>(),
                    provider.GetRequiredService<IFavoriteStore>(),
                    provider.GetRequiredService<IFileReveal>(),
                    provider.GetRequiredService<IDialogService>(),
                    provider.GetRequiredService<HymnLibraryScanner>(),
                    music,
                    HymnLibraryLocation.LegacyFolder(AppContext.BaseDirectory),
                    Array.Empty<string>(),
                    provider.GetRequiredService<Translations>(),
                    MediaFolderList.Read(settings),
                    provider.GetRequiredService<IDriveSource>(),
                    provider.GetRequiredService<IUiScheduler>(),
                    hymnsFolder: HymnsFolder(settings));
            });
            services.AddSingleton<PlaylistSession>();
            services.AddTransient<PlaylistViewModel>();
            services.AddSingleton<IUiScheduler, AvaloniaUiScheduler>();
            services.AddSingleton(provider => new AudienceViewModel(
                provider.GetRequiredService<IPlaybackService>(),
                provider.GetRequiredService<IUiScheduler>(),
                // Twenty steps at 20 ms is about a 400 ms fade.
                new TimerPlaybackClock(provider.GetRequiredService<IUiScheduler>(), 20)));
            services.AddSingleton<IPlaybackClock, TimerPlaybackClock>();
            // Each ramp step is 20 volume units. 100 ms per step is about half a second down and half a second up.
            services.AddSingleton(provider => new Crossfade(
                provider.GetRequiredService<IPlaybackService>(),
                provider.GetRequiredService<ISettingsStore>(),
                new TimerPlaybackClock(provider.GetRequiredService<IUiScheduler>(), 100)));
            services.AddTransient<PlayerViewModel>();
            services.AddSingleton<IThemeApplier>(provider => new AvaloniaThemeApplier(
                provider.GetRequiredService<ILoggingService>(),
                provider.GetRequiredService<IDialogService>(),
                provider.GetRequiredService<Translations>()));

            var provider = services.BuildServiceProvider();
            var log = provider.GetRequiredService<ILoggingService>();
            var errors = UnhandledErrorReporter.Shared ?? new UnhandledErrorReporter(log);
            UnhandledErrorReporter.Shared = errors;
            errors.UseTranslations(() => provider.GetService<Translations>());
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                // Keep the operator window open after OK. A terminating AppDomain exception still exits.
                e.Handled = true;
                errors.ReportUi(e.Exception);
            };
            void ReportStage(int step)
            {
                log.Log("Startup: " + SplashStartup.Text(step, "en"));
                EarlySplash.Report(step);
            }

            log.Log("Startup: services built.");
            provider.GetRequiredService<LoggingSettingSync>();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                LibraryViewModel? operatorLibrary = null;
                var remoteSettings = new RemoteSettingsViewModel(
                    provider.GetRequiredService<ISettingsStore>(),
                    provider.GetRequiredService<IRemoteControlHost>(),
                    provider.GetRequiredService<IWirelessLink>(),
                    provider.GetRequiredService<IWirelessAccessPoint>(),
                    provider.GetRequiredService<Translations>(),
                    provider.GetRequiredService<IUiScheduler>(),
                    mdns: provider.GetRequiredService<IRemoteMdns>());
                // Closing the splash is the last window. OnLastWindowClose would exit before the operator opens.
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                ReportStage(SplashStartup.Settings);
                var savedLanguage = provider.GetRequiredService<ISettingsStore>()
                    .GetSetting(SettingKeys.Language, Translations.DefaultLanguage);
                EarlySplash.UseLanguage(savedLanguage);
                ReportStage(SplashStartup.Theme);
                ApplySavedTheme(provider);
                ReportStage(SplashStartup.Interface);

                Dispatcher.UIThread.Post(BuildOperatorShell, DispatcherPriority.Background);

                void BuildOperatorShell()
                {
                    var mainWindow = new MainWindow
                    {
                        DataContext = provider.GetRequiredService<PlayerViewModel>()
                    };
                    PlaylistViewModel? playlist = null;
                    if (mainWindow.Playlist is not null)
                    {
                        playlist = provider.GetRequiredService<PlaylistViewModel>();
                        mainWindow.Playlist.DataContext = playlist;
                        mainWindow.WirePlaylist(playlist);
                    }

                    var filePicker = (FilePickerService)provider.GetRequiredService<IFilePickerService>();
                    mainWindow.Initialize(filePicker);
                    mainWindow.UseScreenSelection(provider.GetRequiredService<ISettingsStore>());
                    var releaseSource = new GitHubReleaseSource();
                    var updateChannel = StartupSelection.Updates(
                        OperatingSystem.IsWindows(),
                        Environment.GetEnvironmentVariable("FLATPAK_ID"));
                    IUpdateInstaller? updateInstaller = updateChannel == UpdateChannel.Windows
                        ? new WindowsUpdateInstaller()
                        : null;
                    mainWindow.UseSettings(() =>
                    {
                        var translations = provider.GetRequiredService<Translations>();
                        var settings = provider.GetRequiredService<ISettingsStore>();
                        var hymns = HymnsFolder(settings);
                        return new SettingsViewModel(
                            translations,
                            new GeneralSettingsViewModel(
                                settings,
                                translations,
                                provider.GetRequiredService<IEngineAvailability>().IsLibVlcAvailable,
                                EngineHost()),
                            new FoldersSettingsViewModel(
                                settings,
                                hymns,
                                translations,
                                () => filePicker.PickFolderAsync(),
                                folderAdded: path => operatorLibrary?.ShowMediaFolder(path),
                                folderRemoved: path => operatorLibrary?.HideMediaFolder(path),
                                hymnsChanged: path => operatorLibrary?.RetargetHymns(path)),
                            new TextWallpaperViewModel(settings, translations, () => filePicker.PickImageAsync()),
                            new ScreenSettingsViewModel(
                                settings,
                                new AvaloniaDisplayLayout(mainWindow.Screens),
                                translations),
                            new AppearanceSettingsViewModel(
                                settings,
                                provider.GetRequiredService<IThemeApplier>(),
                                provider.GetRequiredService<IFileReveal>(),
                                Path.Combine(AppDataLocation.GetDirectory(), "Themes"),
                                () => new ThemeCatalog(provider.GetRequiredService<ILoggingService>())
                                    .Discover(new[] { Path.Combine(AppDataLocation.GetDirectory(), "Themes") }),
                                translations),
                            new AboutSettingsViewModel(translations),
                            new UpdatesSettingsViewModel(
                                new UpdateCheck(releaseSource),
                                updateChannel,
                                translations,
                                installer: updateInstaller,
                                ui: provider.GetRequiredService<IUiScheduler>()),
                            remoteSettings);
                    });

                    ReportStage(SplashStartup.Media);
                    Dispatcher.UIThread.Post(() => LoadHymns(mainWindow, playlist), DispatcherPriority.Background);
                }

                void LoadHymns(MainWindow mainWindow, PlaylistViewModel? playlist)
                {
                    if (mainWindow.Library is not null)
                    {
                        var library = provider.GetRequiredService<LibraryViewModel>();
                        operatorLibrary = library;
                        library.OpenFolderSettings = mainWindow.OpenFolderSettings;
                        mainWindow.Library.DataContext = library;
                        // Drive arrival has no shared window message, so a short poll shows and hides the USB tab.
                        var driveWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                        driveWatch.Tick += (_, _) => library.RefreshDrives();
                        driveWatch.Start();
                        mainWindow.Closed += (_, _) => driveWatch.Stop();
                        if (playlist is not null)
                        {
                            library.Enqueue = playlist.Add;
                            library.PlayInPlaylist = playlist.PlayFromLibraryAsync;
                            library.FavoritesChanged = playlist.RefreshFavoriteMarks;
                            playlist.FavoritesChanged = library.RefreshFavorites;
                        }
                    }

                    ReportStage(SplashStartup.Visualizer);
                    Dispatcher.UIThread.Post(() => OpenAudience(mainWindow, playlist), DispatcherPriority.Background);
                }

                void OpenAudience(MainWindow mainWindow, PlaylistViewModel? playlist)
                {
                    var playback = provider.GetRequiredService<IPlaybackService>();
                    var transport = mainWindow.DataContext as PlayerViewModel;
                    if (transport is not null && playlist is not null)
                    {
                        transport.EndOfTrack += (_, _) => _ = playlist.HandleEndOfTrackAsync();
                        transport.StartSelection = playlist.StartTransportPlayAsync;
                        playback.PlaybackStateChanged += (_, _) =>
                            Dispatcher.UIThread.Post(playlist.Refresh);
                        var taskbar = new MediaThumbnailToolbar(
                            transport,
                            playlist,
                            provider.GetRequiredService<IThumbnailToolbarService>(),
                            provider.GetRequiredService<Translations>());
                        var systemMedia = new SystemMediaSync(
                            transport,
                            playlist,
                            provider.GetRequiredService<ISystemMediaService>(),
                            provider.GetRequiredService<IUiScheduler>());
                        var remoteSync = new RemoteControlSync(
                            transport,
                            playlist,
                            provider.GetRequiredService<IRemoteControlHost>(),
                            provider.GetRequiredService<IUiScheduler>(),
                            library: operatorLibrary,
                            worker: work => Task.Run(work));
                        mainWindow.Closed += (_, _) =>
                        {
                            taskbar.Close();
                            systemMedia.Close();
                            remoteSync.Close();
                            remoteSettings.Dispose();
                        };
                    }
                    else
                    {
                        mainWindow.Closed += (_, _) => remoteSettings.Dispose();
                    }

                    var audience = provider.GetRequiredService<AudienceViewModel>();
                    var mediaWindow = new MediaWindow
                    {
                        DataContext = audience
                    };
                    var appearanceStore = provider.GetRequiredService<ISettingsStore>();
                    MiniPlayerWindow? miniPlayer = null;
                    if (transport is not null && playlist is not null)
                    {
                        var hotkeys = new OperatorHotkeys(
                            transport,
                            playlist,
                            () => mainWindow.LibrarySearchHasFocus,
                            mainWindow.FocusLibrarySearch,
                            mainWindow.ClearLibrarySearchFocus,
                            mainWindow.Activate);
                        mainWindow.UseHotkeys(hotkeys);
                        mediaWindow.UseHotkeys(hotkeys);
                        miniPlayer = new MiniPlayerWindow();
                        miniPlayer.Attach(mainWindow, transport, playlist, hotkeys);
                    }

                    var overlay = new AudienceOverlayViewModel(
                        playback,
                        AudienceAppearance.Read(appearanceStore),
                        new TimeoutScheduler(provider.GetRequiredService<IUiScheduler>(), TimeSpan.FromSeconds(3)),
                        playPause: transport is null ? null : () => transport.TogglePlayPauseCommand.Execute(null),
                        settings: appearanceStore);
                    mediaWindow.AttachOverlay(overlay);
                    mainWindow.UseOverlay(overlay);
                    mainWindow.MatchAudience(audience);
                    miniPlayer?.UseOverlay(overlay);
                    miniPlayer?.MatchAudience(audience);
                    var frames = playback is EnginePlayback ? new LatestVideoFrame() : null;
                    audience.PropertyChanged += (_, change) =>
                    {
                        if (change.PropertyName is nameof(AudienceViewModel.IsVideoVisible)
                            or nameof(AudienceViewModel.IsImageVisible)
                            or nameof(AudienceViewModel.ImagePath)
                            or nameof(AudienceViewModel.Phase)
                            or nameof(AudienceViewModel.CoversIdle))
                            Dispatcher.UIThread.Post(() =>
                            {
                                if (!audience.IsVideoVisible)
                                {
                                    frames?.Cancel();
                                    mediaWindow.VideoSurface?.Clear();
                                }

                                mainWindow.MatchAudience(audience);
                                miniPlayer?.MatchAudience(audience);
                            });
                    };
                    if (playback is EnginePlayback engine && frames is not null)
                    {
                        engine.FrameReady += (_, frame) =>
                            frames.Offer(
                                frame,
                                work => Dispatcher.UIThread.Post(work),
                                latest =>
                                {
                                    if (!audience.IsVideoVisible)
                                        return;

                                    mediaWindow.VideoSurface?.Present(latest);
                                    mainWindow.ShowPreviewFrame(latest);
                                    miniPlayer?.ShowPreviewFrame(latest);
                                });
                    }

                    mainWindow.Closed += (_, _) =>
                    {
                        mediaWindow.Shutdown();
                        miniPlayer?.Shutdown();
                    };
                    desktop.Exit += (_, _) =>
                    {
                        mediaWindow.Shutdown();
                        miniPlayer?.Shutdown();
                    };

                    WindowArrangement? arrangement = null;
                    mainWindow.Opened += (_, _) =>
                    {
                        if (provider.GetRequiredService<IThumbnailToolbarService>() is WindowsThumbnailToolbarService taskbar
                            && mainWindow.TryGetPlatformHandle() is { Handle: var handle }
                            && handle != IntPtr.Zero)
                            taskbar.Bind(mainWindow);

                        if (provider.GetRequiredService<ISystemMediaService>() is WindowsSystemMediaService windowsMedia
                            && mainWindow.TryGetPlatformHandle() is { Handle: var mediaHandle }
                            && mediaHandle != IntPtr.Zero)
                            windowsMedia.Bind(mainWindow);

                        var settings = provider.GetRequiredService<ISettingsStore>();
                        arrangement = new WindowArrangement(
                            mainWindow,
                            mediaWindow,
                            new AvaloniaDisplayLayout(mainWindow.Screens),
                            () => settings.GetSetting(SettingKeys.SelectedScreen),
                            provider.GetRequiredService<ILoggingService>(),
                            settings);
                        arrangement.Apply();
                    };
                    mediaWindow.Opened += (_, _) => arrangement?.Apply();

                    desktop.MainWindow = mainWindow;
                    mainWindow.Show();
                    mediaWindow.Show();
                    EarlySplash.Close();
                    log.Log("Startup: operator and audience windows shown.");
                    desktop.Exit += (_, _) =>
                    {
                        remoteSettings.Stop();
                        provider.Dispose();
                    };
                    desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
                    // The splash has closed. A saved switch starts the host only after that.
                    remoteSettings.StartSaved();
                }
            }

            base.OnFrameworkInitializationCompleted();
        }

        private static string HymnsFolder(ISettingsStore settings) =>
            new HymnLibraryLocation().Resolve(
                MusicRoot(),
                HymnLibraryLocation.LegacyFolder(AppContext.BaseDirectory),
                _ => true,
                settings.GetSetting(SettingKeys.HymnsFolder, string.Empty));

        private static string MusicRoot()
        {
            var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            return string.IsNullOrWhiteSpace(music)
                ? Path.Combine(Path.GetTempPath(), "Adoracion")
                : music;
        }

        private static EnginePlatform EngineHost()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID")))
                return EnginePlatform.Flatpak;
            if (OperatingSystem.IsWindows())
                return EnginePlatform.Windows;
            return EnginePlatform.Linux;
        }

        private static void ApplySavedTheme(System.IServiceProvider provider)
        {
            var root = Path.Combine(AppDataLocation.GetDirectory(), "Themes");
            Directory.CreateDirectory(root);
            var settings = provider.GetRequiredService<ISettingsStore>();
            var choice = ThemeSelection.Resolve(
                settings.GetSetting(SettingKeys.ThemeName, "default"),
                settings.GetSetting(SettingKeys.ThemeMode, "Dark"),
                new ThemeCatalog(provider.GetRequiredService<ILoggingService>()).Discover(new[] { root }));
            var applier = provider.GetRequiredService<IThemeApplier>();
            if (!applier.Apply(choice).Applied)
                applier.Apply(new ThemeChoice(ThemeMode.Dark, null));
        }
    }
}