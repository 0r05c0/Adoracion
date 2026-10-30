using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Infrastructure.DependencyInjection;
using Adoracion.Infrastructure.Services;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Scheduling;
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
            services.AddSingleton<IUiScheduler, AvaloniaUiScheduler>();
            services.AddSingleton<IPlaybackClock, TimerPlaybackClock>();
            services.AddTransient<PlayerViewModel>();

            var provider = services.BuildServiceProvider();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Resolve the main window and inject dependencies
                var mainWindow = new Views.MainWindow
                {
                    DataContext = provider.GetRequiredService<PlayerViewModel>()
                };

                var playback = provider.GetRequiredService<IPlaybackService>();
                if (playback is not PlaybackService adapter)
                    throw new InvalidOperationException("The composition root expected the LibVLC playback adapter.");

                var filePicker = (FilePickerService)provider.GetRequiredService<IFilePickerService>();

                adapter.InitializeCore();
                adapter.CreateMediaPlayer();

                var mediaWindow = new MediaWindow();
                MediaWindowInstance = mediaWindow;
                if (mediaWindow.VideoViewer is null)
                    throw new InvalidOperationException("Media window is missing the interim video view.");

                mediaWindow.VideoViewer.Initialize(adapter);
                mainWindow.Initialize(filePicker);

                // Wire up closing logic
                mainWindow.Closed += (s, e) => mediaWindow.Close();

                // Open MediaWindow alongside the main window
                mediaWindow.Show();

                // Ensure MediaWindow closes when the application exits
                desktop.Exit += (s, e) => mediaWindow.Close();

                desktop.MainWindow = mainWindow;
                desktop.Exit += (s, e) => provider.Dispose();
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}