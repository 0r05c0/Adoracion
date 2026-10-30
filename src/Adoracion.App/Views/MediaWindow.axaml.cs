using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using System;
using System.IO;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private VLCViewer? _vlcViewer;
        private ImageViewer? _imgViewer;

        public MediaWindow()
        {
            InitializeComponent();
            _vlcViewer = this.FindControl<VLCViewer>("VlcViewer");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");
        }

        /// <summary>
        /// Gets the interim video view so the composition root can bind the playback adapter.
        /// </summary>
        public VLCViewer? VideoViewer => _vlcViewer;

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Shows a video in the interim viewer, or an image in the image viewer.
        /// </summary>
        /// <param name="path">The media file to show.</param>
        public void ShowMedia(string path)
        {
            Console.WriteLine($"[MediaWindow] ShowMedia called with path: {path}");
            var ext = Path.GetExtension(path)?.ToLowerInvariant();

            if (ext == ".mp4" || ext == ".avi" || ext == ".mkv" || ext == ".webm")
            {
                Console.WriteLine("[MediaWindow] Detected video file");
                if (_imgViewer != null) _imgViewer.IsVisible = false;
                if (_vlcViewer != null) _vlcViewer.IsVisible = true;
            }
            else
            {
                Console.WriteLine("[MediaWindow] Detected image file");
                if (_vlcViewer != null) _vlcViewer.IsVisible = false;
                if (_imgViewer != null)
                {
                    _imgViewer.IsVisible = true;
                    _imgViewer.SetImage(path);
                }
            }
        }
    }
}
