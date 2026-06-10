using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using LibVLCSharp.Shared;
using LibVLCSharp.Avalonia;

namespace Adoracion.App.Views
{
    public partial class VLCViewer : UserControl
    {
        private MediaPlayer? _mediaPlayer;

        public VLCViewer()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Called by the composition root (App.axaml.cs) to inject the native MediaPlayer.
        /// </summary>
        public void Initialize(MediaPlayer mediaPlayer)
        {
            _mediaPlayer = mediaPlayer;
            var videoView = this.FindControl<VideoView>("VideoPlayer");
            if (videoView != null)
                videoView.MediaPlayer = _mediaPlayer;
        }
    }
}