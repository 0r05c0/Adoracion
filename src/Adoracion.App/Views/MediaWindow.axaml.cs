using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using LibVLCSharp.Shared;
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

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Displays a media file. Shows VLCViewer for video files and ImageViewer for images.
        /// </summary>
        public void ShowMedia(string path, MediaPlayer mediaPlayer)
        {
            var ext = Path.GetExtension(path)?.ToLowerInvariant();

            if (ext == ".mp4" || ext == ".avi" || ext == ".mkv" || ext == ".webm")
            {
if (_imgViewer != null) _imgViewer.IsVisible = false;
if (_vlcViewer != null)
{
    _vlcViewer.IsVisible = true;
    _vlcViewer.Initialize(mediaPlayer);
}
            }
            else
            {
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