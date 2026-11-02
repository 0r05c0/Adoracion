using System;
using System.IO;
using System.Linq;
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
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.Core.Localization;
using Adoracion.Core.Themes;
using Adoracion.Core.Media;
using Adoracion.Infrastructure.Settings;
using Adoracion.App.Views;
using Adoracion.App.ViewModels;
using Adoracion.App.Services;

namespace Adoracion.App
{
    public partial class App : Application
    {
        // Expose the MediaWindow instance so other views can use it
        public static MediaWindow? MediaWindowInstance { get; private set; }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            // Setup DI container
            var services = new ServiceCollection();
            services.AddAdoracionInfrastructure(); // registers logging and playback service
            services.AddSingleton<IFilePickerService, FilePickerService>();
            services.AddSingleton<IDialogService, AvaloniaDialogService>();
            var windows = OperatingSystem.IsWindows();
            services.AddSingleton<IFileReveal>(_ => StartupSelection.Reveal(windows) == StartupSelection.Windows
                ? (IFileReveal)new WindowsFileReveal()
                : new LinuxFileReveal());
            services.AddSingleton<IDriveSource>(_ => StartupSelection.Drives(windows) == StartupSelection.Windows
                ? (IDriveSource)new WindowsDriveSource()
                : new LinuxDriveSource());
            services.AddSingleton(_ => new HymnLibraryScanner(MediaPathComparer.ForCurrentSystem()));
            services.AddTransient(provider =>
            {
                var music = MusicRoot();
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
                    MediaFolderList.Read(provider.GetRequiredService<ISettingsStore>()));
            });
            services.AddSingleton<PlaylistSession>();
            services.AddTransient<PlaylistViewModel>();
            services.AddSingleton<IUiScheduler, AvaloniaUiScheduler>();
            services.AddSingleton<IPlaybackClock, TimerPlaybackClock>();
            services.AddTransient<PlayerViewModel>();
            services.AddSingleton<IThemeApplier>(provider => new AvaloniaThemeApplier(
                provider.GetRequiredService<ILoggingService>(),
                provider.GetRequiredService<IDialogService>(),
                provider.GetRequiredService<Translations>()));

            var provider = services.BuildServiceProvider();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Closing the splash is the last window. OnLastWindowClose would exit before the operator opens.
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                try
                {
                    ApplySavedTheme(provider);

                    var splashModel = new SplashViewModel(provider.GetRequiredService<Translations>());
                    var splash = new SplashWindow { DataContext = splashModel };
                    splash.Show();

                    // Resolve the main window and inject dependencies
                    var mainWindow = new Views.MainWindow
                    {
                        DataContext = provider.GetRequiredService<PlayerViewModel>()
                    };
                    if (mainWindow.Library is not null)
                        mainWindow.Library.DataContext = provider.GetRequiredService<LibraryViewModel>();
                    PlaylistViewModel? playlist = null;
                    if (mainWindow.Playlist is not null)
                    {
                        playlist = provider.GetRequiredService<PlaylistViewModel>();
                        mainWindow.Playlist.DataContext = playlist;
                        mainWindow.WirePlaylist(playlist);
                        if (playlist.Files is not null)
                            mainWindow.AttachPlaylistFiles(playlist.Files);
                        if (mainWindow.Library?.DataContext is LibraryViewModel library)
                            library.Enqueue = playlist.Add;
                    }

                    var playback = provider.GetRequiredService<IPlaybackService>();
                    var filePicker = (FilePickerService)provider.GetRequiredService<IFilePickerService>();

                    var audience = new AudienceViewModel();
                    var mediaWindow = new MediaWindow
                    {
                        DataContext = audience
                    };
                    mediaWindow.AttachVisualizer(new VisualizerViewModel(playback));
                    mediaWindow.AttachOverlay(new AudienceOverlayViewModel(
                        playback,
                        AudienceAppearance.Read(provider.GetRequiredService<ISettingsStore>()),
                        new TimeoutScheduler(provider.GetRequiredService<IUiScheduler>(), TimeSpan.FromSeconds(3))));
                    MediaWindowInstance = mediaWindow;
                    if (playback is EnginePlayback engine)
                    {
                        engine.FrameReady += (_, frame) =>
                            Dispatcher.UIThread.Post(() =>
                            {
                                mediaWindow.VideoSurface?.Present(frame);
                                mainWindow.Preview?.Present(frame);
                            });
                    }

                    mainWindow.Initialize(filePicker);

                    // Wire up closing logic
                    mainWindow.Closed += (s, e) => mediaWindow.Close();

                    splashModel.SetStatus("Splash_Visualizer");
                    splash.Close();

                    // Open MediaWindow alongside the main window
                    mediaWindow.Show();

                    // Ensure MediaWindow closes when the application exits
                    desktop.Exit += (s, e) => mediaWindow.Close();

                    mainWindow.Opened += (_, _) =>
                    {
                        PlaceOperator(mainWindow, provider);
                        PlaceAudience(mainWindow, mediaWindow, provider);
                    };

                    mainWindow.UseSettings(() =>
                    {
                        var translations = provider.GetRequiredService<Translations>();
                        var settings = provider.GetRequiredService<ISettingsStore>();
                        var hymns = new HymnLibraryLocation().Resolve(
                            MusicRoot(),
                            HymnLibraryLocation.LegacyFolder(AppContext.BaseDirectory),
                            _ => true);
                        return new SettingsViewModel(
                            translations,
                            new GeneralSettingsViewModel(
                                settings,
                                translations,
                                provider.GetRequiredService<IEngineAvailability>().IsLibVlcAvailable,
                                EngineHost()),
                            new FoldersSettingsViewModel(
                                settings,
                                provider.GetRequiredService<IDialogService>(),
                                hymns,
                                translations),
                            new TextWallpaperViewModel(settings, translations),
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
                                translations));
                    });
                    desktop.MainWindow = mainWindow;
                    desktop.Exit += (s, e) => provider.Dispose();
                }
                finally
                {
                    desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
                }
            }

            base.OnFrameworkInitializationCompleted();
        }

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

        private static void PlaceOperator(MainWindow window, System.IServiceProvider provider)
        {
            var layout = new AvaloniaDisplayLayout(window.Screens);
            var settings = provider.GetRequiredService<ISettingsStore>();
            var selection = new DisplaySelection(layout, () => settings.GetSetting(SettingKeys.SelectedScreen));
            var op = layout.Screens.FirstOrDefault(screen => screen.Id == selection.Current.OperatorId);
            if (op is null)
                return;

            WindowPlacement.MoveTo(window, DisplayPlacement.Maximize(op));
        }

        private static void PlaceAudience(MainWindow window, MediaWindow audience, System.IServiceProvider provider)
        {
            var layout = new AvaloniaDisplayLayout(window.Screens);
            var settings = provider.GetRequiredService<ISettingsStore>();
            var selection = new DisplaySelection(layout, () => settings.GetSetting(SettingKeys.SelectedScreen));
            var bounds = DisplayPlacement.Audience(layout.Screens, selection.Current);
            if (bounds is { } rect)
                WindowPlacement.FillScreen(audience, rect);
        }
    }
}