using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Infrastructure.DependencyInjection;
using Adoracion.Core.Interfaces;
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
            services.AddTransient<PlayerViewModel>();

            var provider = services.BuildServiceProvider();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Resolve the main window and inject dependencies
                var mainWindow = new Views.MainWindow
                {
                    DataContext = provider.GetRequiredService<PlayerViewModel>()
                };

                // The composition root wires up the native types so they don't leak into Core
                var playbackService = provider.GetRequiredService<Adoracion.Infrastructure.Services.PlaybackService>();
                var filePicker = (FilePickerService)provider.GetRequiredService<IFilePickerService>();

                // Initialize LibVLC core and create MediaPlayer before any UI uses it
                playbackService.InitializeCore();
                playbackService.CreateMediaPlayer();

                // Create MediaWindow first and store instance
                var mediaWindow = new MediaWindow();
                MediaWindowInstance = mediaWindow;

                // Now initialize main window with the ready MediaPlayer
                mainWindow.Initialize(playbackService.Player, filePicker);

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