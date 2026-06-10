using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Adoracion.App.Services;
using LibVLCSharp.Avalonia;
using LibVLCSharp.Shared;

namespace Adoracion.App.Views
{
    /// <summary>
    /// Code-behind for the main window.
    /// View-layer concerns only: native VideoView wiring and window lifecycle.
    /// File picking is delegated to <see cref="FilePickerService"/> which is
    /// called by the ViewModel command, not directly by this class.
    /// </summary>
    public partial class MainWindow : Window
    {
        // These are injected by App.axaml.cs via Initialize() after construction,
        // keeping the parameterless constructor available for the XAML designer.
        private MediaPlayer? _mediaPlayer;
        private FilePickerService? _filePickerService;

        public MainWindow()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Called from the composition root (App.axaml.cs) to inject the native
        /// MediaPlayer (Infrastructure concern) and the FilePickerService.
        /// This keeps the constructor clean and the designer happy.
        /// </summary>
        public void Initialize(MediaPlayer? mediaPlayer, FilePickerService filePickerService)
        {
            _mediaPlayer      = mediaPlayer;
            _filePickerService = filePickerService;
        }

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);

            // Give FilePickerService the window reference it needs
            _filePickerService?.Initialize(this);

            // Assign MediaPlayer only after the native HWND is fully created
            Dispatcher.UIThread.Post(() =>
            {
                var videoPlayer = this.FindControl<VideoView>("VideoPlayer");
                if (videoPlayer != null)
                    videoPlayer.MediaPlayer = _mediaPlayer;
            }, DispatcherPriority.Background);
        }
    }
}