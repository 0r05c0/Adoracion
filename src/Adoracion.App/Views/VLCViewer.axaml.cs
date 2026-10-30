using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Adoracion.Infrastructure.Services;
using LibVLCSharp.Avalonia;

namespace Adoracion.App.Views
{
    public partial class VLCViewer : UserControl
    {
        private PlaybackService? _playback;

        public VLCViewer()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Binds the interim video surface to the LibVLC adapter.
        /// </summary>
        /// <param name="playback">The adapter created by the composition root.</param>
        public void Initialize(PlaybackService playback)
        {
            _playback = playback ?? throw new System.ArgumentNullException(nameof(playback));
            if (IsLoaded)
                AttachPlayer();
            else
                Loaded += OnLoaded;
        }

        private void OnLoaded(object? sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            AttachPlayer();
        }

        private void AttachPlayer()
        {
            var videoView = this.FindControl<VideoView>("VideoPlayer");
            if (videoView != null && _playback != null)
                videoView.MediaPlayer = _playback.GetLibVlcPlayer();
        }
    }
}
