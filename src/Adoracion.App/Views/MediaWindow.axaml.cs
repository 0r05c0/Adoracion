using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using System;
using System.IO;
using Adoracion.App.Controls;
using Adoracion.App.ViewModels;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private VideoSurface? _videoSurface;
        private ImageViewer? _imgViewer;

        public MediaWindow()
        {
            InitializeComponent();
            _videoSurface = this.FindControl<VideoSurface>("VideoSurfaceControl");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");
        }

        /// <summary>
        /// Gets the surface that paints frames from the active engine.
        /// </summary>
        public VideoSurface? VideoSurface => _videoSurface;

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
            if (DataContext is AudienceViewModel audience)
            {
                audience.Show(path);
                if (audience.IsImageVisible)
                    _imgViewer?.SetImage(path);
                return;
            }

            var ext = Path.GetExtension(path)?.ToLowerInvariant();

            if (ext == ".mp4" || ext == ".avi" || ext == ".mkv" || ext == ".webm")
            {
                Console.WriteLine("[MediaWindow] Detected video file");
                if (_imgViewer != null) _imgViewer.IsVisible = false;
                if (_videoSurface != null) _videoSurface.IsVisible = true;
            }
            else
            {
                Console.WriteLine("[MediaWindow] Detected image file");
                if (_videoSurface != null) _videoSurface.IsVisible = false;
                if (_imgViewer != null)
                {
                    _imgViewer.IsVisible = true;
                    _imgViewer.SetImage(path);
                }
            }
        }
    }
}
